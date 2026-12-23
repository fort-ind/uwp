using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Toolkit.Uwp.Notifications;
using Windows.ApplicationModel.Background;
using Windows.Storage;
using Windows.UI.Notifications;

namespace Fort.ind_UWP
{
    public static class SocialToastActions
    {
        private const string FailedAccountKey = "account";

        private const string FailedNoteKey = "note";

        private const string FailedTextKey = "text";

        private const int MaximumTagLength = 64;

        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(25);

        public static async Task EnsureRegisteredAsync()
        {
            try
            {
                if (!await SocialNotificationService.RequestBackgroundAccessAsync()) return;
                if (FindRegistration() != null) return;

                var builder = new BackgroundTaskBuilder { Name = AppConstants.SocialToastActionTaskName };
                builder.SetTrigger(new ToastNotificationActionTrigger());
                builder.Register();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: could not register the toast actions", ex);
            }
        }

        public static void Unregister()
        {
            try
            {
                foreach (var registration in BackgroundTaskRegistration.AllTasks.Values.ToList())
                {
                    if (string.Equals(registration.Name, AppConstants.SocialToastActionTaskName, StringComparison.Ordinal))
                    {
                        registration.Unregister(false);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: could not unregister the toast actions", ex);
            }
        }

        private static IBackgroundTaskRegistration FindRegistration()
        {
            foreach (var registration in BackgroundTaskRegistration.AllTasks.Values)
            {
                if (string.Equals(registration.Name, AppConstants.SocialToastActionTaskName, StringComparison.Ordinal))
                {
                    return registration;
                }
            }

            return null;
        }

        public static ToastQuickReply QuickReplyFor(SocialNote note, string account)
        {
            try
            {
                if (note == null || string.IsNullOrEmpty(note.Id) || string.IsNullOrEmpty(account)) return null;
                if (FindRegistration() == null) return null;

                var canReply = SocialPermissions.Has(SocialPermissions.WriteNotes);
                var canLike = SocialPermissions.Has(SocialPermissions.WriteReactions) && string.IsNullOrEmpty(note.MyReaction);
                if (!canReply && !canLike) return null;

                var handle = note.User == null ? "" : note.User.Handle;
                return new ToastQuickReply
                {
                    NoteId = note.Id,
                    Account = account,
                    Placeholder = LocalizedStrings.Format("SocialComposeReplyPlaceholderFormat", handle),
                    ReplyText = canReply ? LocalizedStrings.Get("SocialToastReplyButton") : null,
                    LikeText = canLike ? LocalizedStrings.Get("SocialToastLikeButton") : null
                };
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: no quick reply for this toast", ex);
                return null;
            }
        }

        public static ToastMarkAllRead MarkAllReadFor(string account)
        {
            try
            {
                if (string.IsNullOrEmpty(account) || FindRegistration() == null) return null;

                return new ToastMarkAllRead
                {
                    Account = account,
                    Text = LocalizedStrings.Get("SocialToastMarkAllReadButton")
                };
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: no mark-all-read button for this toast", ex);
                return null;
            }
        }

        public static ToastFollowRequest FollowRequestFor(SocialUser user, string account)
        {
            try
            {
                if (user == null || string.IsNullOrEmpty(user.Id) || string.IsNullOrEmpty(account)) return null;
                if (FindRegistration() == null || !SocialPermissions.Has(SocialPermissions.WriteFollowing)) return null;

                return new ToastFollowRequest
                {
                    UserId = user.Id,
                    Account = account,
                    AcceptText = LocalizedStrings.Get("SocialToastAcceptButton"),
                    RejectText = LocalizedStrings.Get("SocialToastRejectButton")
                };
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: no follow request buttons for this toast", ex);
                return null;
            }
        }

        public static ToastChatReply ChatReplyFor(string key, string name, string account)
        {
            try
            {
                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(account)) return null;
                if (FindRegistration() == null || !SocialPermissions.Has(SocialPermissions.WriteChat)) return null;

                return new ToastChatReply
                {
                    UserId = SocialChatKeys.UserIdOf(key),
                    RoomId = SocialChatKeys.RoomIdOf(key),
                    Account = account,
                    Placeholder = LocalizedStrings.Format("SocialChatToastReplyPlaceholderFormat", name ?? ""),
                    SendText = LocalizedStrings.Get("SocialChatToastSendButton")
                };
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: no chat reply for this toast", ex);
                return null;
            }
        }

        public static bool IsToastAction(IBackgroundTaskInstance instance)
        {
            return instance != null && instance.Task != null
                   && string.Equals(instance.Task.Name, AppConstants.SocialToastActionTaskName, StringComparison.Ordinal);
        }

        public static async Task RunAsync(IBackgroundTaskInstance instance)
        {
            var deferral = instance.GetDeferral();
            using (var cts = new CancellationTokenSource(Budget))
            {
                BackgroundTaskCanceledEventHandler onCanceled = (sender, reason) =>
                {
                    Debug.WriteLine($"SocialToastActions: the toast action was cancelled - {reason}");
                    try
                    {
                        cts.Cancel();
                    }
                    catch (ObjectDisposedException)
                    {
                        Debug.WriteLine("SocialToastActions: the action had already finished when it was cancelled");
                    }
                };
                instance.Canceled += onCanceled;

                try
                {
                    var details = instance.TriggerDetails as ToastNotificationActionTriggerDetail;
                    if (details != null) await HandleAsync(details, cts.Token);
                }
                catch (Exception ex)
                {
                    AppLog.Error("SocialToastActions: the toast action failed", ex);
                }
                finally
                {
                    instance.Canceled -= onCanceled;
                    deferral.Complete();
                }
            }
        }

        private static async Task HandleAsync(ToastNotificationActionTriggerDetail details, CancellationToken cancellationToken)
        {
            ToastArguments arguments;
            try
            {
                arguments = ToastArguments.Parse(details.Argument);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: could not read the toast arguments", ex);
                return;
            }

            string action;
            string noteId;
            string account;
            string userId;
            arguments.TryGetValue(AppConstants.ToastArgumentAction, out action);
            var followAccept = string.Equals(action, AppConstants.ToastActionFollowAccept, StringComparison.Ordinal);
            var followReject = string.Equals(action, AppConstants.ToastActionFollowReject, StringComparison.Ordinal);
            if (followAccept || followReject)
            {
                if (arguments.TryGetValue(AppConstants.ToastArgumentUser, out userId)
                    && arguments.TryGetValue(AppConstants.ToastArgumentAccount, out account)
                    && !string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(account))
                {
                    await RespondToFollowRequestAsync(userId, account, followAccept, cancellationToken);
                }

                return;
            }

            if (string.Equals(action, AppConstants.ToastActionMarkAllRead, StringComparison.Ordinal))
            {
                if (arguments.TryGetValue(AppConstants.ToastArgumentAccount, out account) && !string.IsNullOrEmpty(account))
                {
                    await MarkAllReadAsync(account, cancellationToken);
                }

                return;
            }

            if (string.Equals(action, AppConstants.ToastActionChatReply, StringComparison.Ordinal))
            {
                string roomId;
                arguments.TryGetValue(AppConstants.ToastArgumentUser, out userId);
                arguments.TryGetValue(AppConstants.ToastArgumentRoom, out roomId);
                var key = !string.IsNullOrEmpty(roomId) ? SocialChatKeys.ForRoom(roomId) : userId;
                if (!string.IsNullOrEmpty(key)
                    && arguments.TryGetValue(AppConstants.ToastArgumentAccount, out account)
                    && !string.IsNullOrEmpty(account))
                {
                    object typed = null;
                    if (details.UserInput != null) details.UserInput.TryGetValue(AppConstants.ToastReplyInputId, out typed);
                    await ChatReplyAsync(key, account, typed as string, cancellationToken);
                }

                return;
            }

            if (string.IsNullOrEmpty(action)
                || !arguments.TryGetValue(AppConstants.ToastArgumentNote, out noteId)
                || !arguments.TryGetValue(AppConstants.ToastArgumentAccount, out account)
                || string.IsNullOrEmpty(noteId) || string.IsNullOrEmpty(account))
            {
                return;
            }

            if (string.Equals(action, AppConstants.ToastActionReply, StringComparison.Ordinal))
            {
                object typed = null;
                if (details.UserInput != null) details.UserInput.TryGetValue(AppConstants.ToastReplyInputId, out typed);
                await ReplyAsync(noteId, account, typed as string, cancellationToken);
            }
            else if (string.Equals(action, AppConstants.ToastActionLike, StringComparison.Ordinal))
            {
                await LikeAsync(noteId, account, cancellationToken);
            }
        }

        private static async Task RespondToFollowRequestAsync(string userId, string account, bool accept, CancellationToken cancellationToken)
        {
            string failure;
            try
            {
                failure = await SocialFollowRequestService.RespondInBackgroundAsync(userId, account, accept, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                failure = LocalizedStrings.Get("SocialToastFailedTimeout");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: answering the follow request failed", ex);
                failure = LocalizedStrings.Get("SocialActionErrorGeneric");
            }

            if (failure == null) return;

            var toast = new GroupedToast
            {
                Title = LocalizedStrings.Get(accept ? "SocialToastAcceptFailedTitle" : "SocialToastRejectFailedTitle"),
                Body = failure,
                Attribution = LocalizedStrings.Get("SocialToastAttribution"),
                Group = AppConstants.SocialToastFailureGroup,
                Tag = TagFor("request:", userId)
            };
            toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenNotifications);

            LiveTileService.ShowGroupedToast(toast);
        }

        private static async Task MarkAllReadAsync(string account, CancellationToken cancellationToken)
        {
            string failure;
            try
            {
                failure = await SocialNotificationService.MarkAllReadInBackgroundAsync(account, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                failure = LocalizedStrings.Get("SocialToastFailedTimeout");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: marking notifications read failed", ex);
                failure = LocalizedStrings.Get("SocialActionErrorGeneric");
            }

            if (failure == null) return;

            var toast = new GroupedToast
            {
                Title = LocalizedStrings.Get("SocialToastMarkAllReadFailedTitle"),
                Body = failure,
                Attribution = LocalizedStrings.Get("SocialToastAttribution"),
                Group = AppConstants.SocialToastFailureGroup,
                Tag = "markAllRead"
            };
            toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenNotifications);

            LiveTileService.ShowGroupedToast(toast);
        }

        private sealed class ReplyAttempt
        {
            public ReplyAttempt(string text)
            {
                Text = text;
            }

            public string Text { get; set; }
        }

        private static async Task ReplyAsync(string noteId, string account, string typed, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(typed)) return;

            var attempt = new ReplyAttempt(typed.Trim());
            string failure;
            try
            {
                failure = await SendReplyAsync(noteId, account, attempt, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                failure = LocalizedStrings.Get("SocialToastFailedTimeout");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: the reply failed", ex);
                failure = LocalizedStrings.Get("SocialPostErrorGeneric");
            }

            if (failure != null) ShowReplyFailed(noteId, account, attempt.Text, failure);
        }

        private static async Task<string> SendReplyAsync(string noteId, string account, ReplyAttempt attempt, CancellationToken cancellationToken)
        {
            if (!SocialNotificationService.IsActiveAccount(account)) return LocalizedStrings.Get("SocialToastFailedAccount");

            var token = await MisskeyAuthService.TryGetTokenAsync();
            if (string.IsNullOrEmpty(token)) return LocalizedStrings.Get("SocialToastFailedSignedOut");
            if (!SocialPermissions.Has(SocialPermissions.WriteNotes)) return LocalizedStrings.Get("SocialToastFailedPermission");

            var parent = await SocialApiService.GetNoteAsync(token, noteId, cancellationToken);
            if (parent.Status != SocialApiStatus.Ok) return ReplyFailureFor(parent.Status, parent.ErrorCode);
            if (!SocialNotificationService.IsActiveAccount(account)) return LocalizedStrings.Get("SocialToastFailedAccount");

            var defaults = SocialPostService.ReplyDefaultsFor(parent.Value, account);
            attempt.Text = SocialPostService.WithReplyPrefix(defaults.Prefix, attempt.Text);

            var body = SocialPostService.BuildReplyBody(parent.Value, defaults, attempt.Text);
            var result = await SocialApiService.CreateNoteAsync(token, body, cancellationToken);
            if (result.Status != SocialApiStatus.Ok) return ReplyFailureFor(result.Status, result.ErrorCode);

            SocialNoteService.Raise(SocialNoteChange.RepliedWith(noteId, result.Value));
            SocialNoteService.Raise(SocialNoteChange.Posted(result.Value));
            return null;
        }

        private static string ReplyFailureFor(SocialApiStatus status, string errorCode)
        {
            switch (status)
            {
                case SocialApiStatus.PermissionDenied:
                    SocialPermissions.Forget(SocialPermissions.WriteNotes);
                    return LocalizedStrings.Get("SocialToastFailedPermission");
                case SocialApiStatus.TokenRejected:
                    return LocalizedStrings.Get("SocialToastFailedSignedOut");
                default:
                    return SocialPostService.MessageFor(status, errorCode);
            }
        }

        private static async Task ChatReplyAsync(string key, string account, string typed, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(typed)) return;

            var text = typed.Trim();
            string failure;
            try
            {
                failure = await SendChatReplyAsync(key, account, text, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                failure = LocalizedStrings.Get("SocialToastFailedTimeout");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: the chat reply failed", ex);
                failure = LocalizedStrings.Get("SocialActionErrorGeneric");
            }

            if (failure != null) ShowChatReplyFailed(key, account, text, failure);
        }

        private static async Task<string> SendChatReplyAsync(string key, string account, string text, CancellationToken cancellationToken)
        {
            if (!SocialNotificationService.IsActiveAccount(account)) return LocalizedStrings.Get("SocialToastFailedAccount");
            if (!LabsService.ChatEnabled) return LocalizedStrings.Get("SocialChatToastFailedLab");

            var token = await MisskeyAuthService.TryGetTokenAsync();
            if (string.IsNullOrEmpty(token)) return LocalizedStrings.Get("SocialToastFailedSignedOut");
            if (!SocialPermissions.Has(SocialPermissions.WriteChat)) return LocalizedStrings.Get("SocialToastFailedPermission");

            if (text.Length > AppConstants.SocialChatMessageMaxLength) return LocalizedStrings.Get("SocialChatErrorTooLong");

            var roomId = SocialChatKeys.RoomIdOf(key);
            var result = roomId != null
                         ? await SocialApiService.SendChatRoomMessageAsync(token, roomId, text, null, cancellationToken)
                         : await SocialApiService.SendChatMessageAsync(token, key, text, null, cancellationToken);
            if (result.Status == SocialApiStatus.Ok)
            {
                await MarkChatReadAsync(key, token, result.Value, cancellationToken);
                return null;
            }

            if (result.Status == SocialApiStatus.PermissionDenied)
            {
                SocialPermissions.Forget(SocialPermissions.WriteChat);
                return LocalizedStrings.Get("SocialToastFailedPermission");
            }

            return SocialChatService.SendFailureText(result.Status, result.ErrorCode);
        }

        private static async Task MarkChatReadAsync(string key, string token, SocialChatMessage sent, CancellationToken cancellationToken)
        {
            try
            {
                SocialChatService.ApplySent(key, sent);

                var roomId = SocialChatKeys.RoomIdOf(key);
                var read = roomId != null
                           ? await SocialApiService.GetChatRoomTimelineAsync(token, roomId, null, null, 1, cancellationToken)
                           : await SocialApiService.GetChatTimelineAsync(token, key, null, null, 1, cancellationToken);
                if (read.Status == SocialApiStatus.Ok) SocialChatService.MarkRead(key);
            }
            catch (OperationCanceledException)
            {
                AppLog.Warning("SocialToastActions: the chat reply was sent, but there was no time left to mark the chat read");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: the chat reply was sent, but marking the chat read failed", ex);
            }
        }

        private static void ShowChatReplyFailed(string key, string account, string text, string reason)
        {
            RememberFailed(AppConstants.SettingSocialChatFailedReply, key, account, text);

            var toast = new GroupedToast
            {
                Title = LocalizedStrings.Get("SocialChatToastReplyFailedTitle"),
                Body = LocalizedStrings.Format("SocialToastReplyFailedBodyFormat", reason),
                Attribution = LocalizedStrings.Get("SocialChatToastAttribution"),
                Group = AppConstants.SocialToastFailureGroup,
                Tag = TagFor("chat:", key)
            };
            toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenChat);
            var roomId = SocialChatKeys.RoomIdOf(key);
            if (roomId != null) toast.AddArgument(AppConstants.ToastArgumentRoom, roomId);
            else toast.AddArgument(AppConstants.ToastArgumentUser, key);
            toast.AddArgument(AppConstants.ToastArgumentAccount, account);
            toast.AddArgument(AppConstants.ToastArgumentRestore, "1");

            LiveTileService.ShowGroupedToast(toast);
        }

        public static string TakeFailedChatReply(string account, string key)
        {
            return TakeFailed(AppConstants.SettingSocialChatFailedReply, account, key);
        }

        private static async Task LikeAsync(string noteId, string account, CancellationToken cancellationToken)
        {
            string failure;
            try
            {
                failure = await SendLikeAsync(noteId, account, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                failure = LocalizedStrings.Get("SocialToastFailedTimeout");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: the like failed", ex);
                failure = LocalizedStrings.Get("SocialActionErrorGeneric");
            }

            if (failure != null) ShowLikeFailed(noteId, account, failure);
        }

        private static async Task<string> SendLikeAsync(string noteId, string account, CancellationToken cancellationToken)
        {
            if (!SocialNotificationService.IsActiveAccount(account)) return LocalizedStrings.Get("SocialToastFailedAccount");

            var token = await MisskeyAuthService.TryGetTokenAsync();
            if (string.IsNullOrEmpty(token)) return LocalizedStrings.Get("SocialToastFailedSignedOut");
            if (!SocialPermissions.Has(SocialPermissions.WriteReactions)) return LocalizedStrings.Get("SocialToastFailedPermission");

            var note = await SocialApiService.GetNoteAsync(token, noteId, cancellationToken);
            if (note.Status != SocialApiStatus.Ok) return LikeFailureFor(note.Status, note.ErrorCode);
            if (!string.IsNullOrEmpty(note.Value.MyReaction)) return null;

            var result = await SocialApiService.ReactAsync(token, noteId, SocialReactions.ToRequestKey(SocialReactions.Like), cancellationToken);
            if (result.Status != SocialApiStatus.Ok && !string.Equals(result.ErrorCode, "ALREADY_REACTED", StringComparison.Ordinal))
            {
                return LikeFailureFor(result.Status, result.ErrorCode);
            }

            SocialNoteService.Raise(SocialNoteChange.Reacted(noteId, account, SocialReactions.Like));
            return null;
        }

        private static string LikeFailureFor(SocialApiStatus status, string errorCode)
        {
            switch (status)
            {
                case SocialApiStatus.PermissionDenied:
                    SocialPermissions.Forget(SocialPermissions.WriteReactions);
                    return LocalizedStrings.Get("SocialToastFailedPermission");
                case SocialApiStatus.TokenRejected:
                    return LocalizedStrings.Get("SocialToastFailedSignedOut");
                default:
                    return LocalizedStrings.Get(string.Equals(errorCode, "NO_SUCH_NOTE", StringComparison.Ordinal)
                                                ? "SocialActionErrorNoSuchNote"
                                                : SocialApiService.ConnectionMessageKey(status) ?? "SocialActionErrorGeneric");
            }
        }

        private static void ShowReplyFailed(string noteId, string account, string text, string reason)
        {
            RememberFailedReply(noteId, account, text);

            var toast = new GroupedToast
            {
                Title = LocalizedStrings.Get("SocialToastReplyFailedTitle"),
                Body = LocalizedStrings.Format("SocialToastReplyFailedBodyFormat", reason),
                Attribution = LocalizedStrings.Get("SocialToastAttribution"),
                Group = AppConstants.SocialToastFailureGroup,
                Tag = TagFor("reply:", noteId)
            };
            toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenNote);
            toast.AddArgument(AppConstants.ToastArgumentNote, noteId);
            toast.AddArgument(AppConstants.ToastArgumentAccount, account);
            toast.AddArgument(AppConstants.ToastArgumentRestore, "1");

            LiveTileService.ShowGroupedToast(toast);
        }

        private static void ShowLikeFailed(string noteId, string account, string reason)
        {
            var toast = new GroupedToast
            {
                Title = LocalizedStrings.Get("SocialToastLikeFailedTitle"),
                Body = reason,
                Attribution = LocalizedStrings.Get("SocialToastAttribution"),
                Group = AppConstants.SocialToastFailureGroup,
                Tag = TagFor("like:", noteId)
            };
            toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenNote);
            toast.AddArgument(AppConstants.ToastArgumentNote, noteId);
            toast.AddArgument(AppConstants.ToastArgumentAccount, account);

            LiveTileService.ShowGroupedToast(toast);
        }

        private static string TagFor(string prefix, string noteId)
        {
            var tag = prefix + noteId;
            return tag.Length > MaximumTagLength ? tag.Substring(0, MaximumTagLength) : tag;
        }

        private static void RememberFailedReply(string noteId, string account, string text)
        {
            RememberFailed(AppConstants.SettingSocialToastFailedReply, noteId, account, text);
        }

        private static void RememberFailed(string settingKey, string noteId, string account, string text)
        {
            try
            {
                var kept = text ?? "";
                if (kept.Length > AppConstants.SocialToastFailedReplyLimit)
                {
                    kept = kept.Substring(0, AppConstants.SocialToastFailedReplyLimit);
                    if (kept.Length > 0 && char.IsHighSurrogate(kept[kept.Length - 1])) kept = kept.Substring(0, kept.Length - 1);
                }

                var stored = new ApplicationDataCompositeValue();
                stored[FailedAccountKey] = account;
                stored[FailedNoteKey] = noteId;
                stored[FailedTextKey] = kept;
                ApplicationData.Current.LocalSettings.Values[settingKey] = stored;
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: could not keep the failed reply", ex);
            }
        }

        public static string TakeFailedReply(string account, string noteId)
        {
            return TakeFailed(AppConstants.SettingSocialToastFailedReply, account, noteId);
        }

        private static string TakeFailed(string settingKey, string account, string noteId)
        {
            try
            {
                var values = ApplicationData.Current.LocalSettings.Values;
                var stored = values[settingKey] as ApplicationDataCompositeValue;
                if (stored == null) return null;

                if (!string.Equals(stored[FailedAccountKey] as string, account, StringComparison.Ordinal)
                    || !string.Equals(stored[FailedNoteKey] as string, noteId, StringComparison.Ordinal))
                {
                    return null;
                }

                values.Remove(settingKey);
                return stored[FailedTextKey] as string;
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialToastActions: could not read the failed reply", ex);
                return null;
            }
        }
    }
}
