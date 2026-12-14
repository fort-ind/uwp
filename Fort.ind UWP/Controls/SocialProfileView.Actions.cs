using System;
using Windows.UI.Core;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed partial class SocialProfileView
    {
        private readonly EventHookups _handlers = new EventHookups();

        private bool _followBusy;

        private void AddNoteHandler(EventHookups handlers)
        {
            handlers.Add(() => SocialNoteService.Changed += SocialNoteService_Changed,
                         () => SocialNoteService.Changed -= SocialNoteService_Changed,
                         () => _feeds.Sweep());
        }

        private async void SocialNoteService_Changed(object sender, SocialNoteChange change)
        {
            try
            {
                if (change == null || change.Kind == SocialNoteChangeKind.Reset) return;

                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                {
                    try
                    {
                        if (!_released) _feeds.ApplyChange(change);
                    }
                    catch (Exception ex)
                    {
                        AppLog.Error("SocialProfileView: could not apply a note change", ex);
                    }
                });
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialProfileView: note change handler failed", ex);
            }
        }

        private void AddFollowHandlers(EventHookups handlers)
        {
            handlers.Add(() =>
                         {
                             SocialFollowService.Changed += SocialFollowService_Changed;
                             LabsService.ChatChanged += LabsService_ChatChanged;
                         },
                         () =>
                         {
                             SocialFollowService.Changed -= SocialFollowService_Changed;
                             LabsService.ChatChanged -= LabsService_ChatChanged;
                         },
                         UpdateFollowButtons);
        }

        private void LabsService_ChatChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("SocialProfileView: could not update the message button", () =>
            {
                if (!_released) UpdateMessageButtons();
            });
        }

        private void UpdateMessageButtons()
        {
            var shown = SocialChatService.CanStartWith(_detail);
            MessageButton.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            CompactMessageButton.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void MessageButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_detail == null || _released) return;

                var userId = _detail.User.Id;
                if (WindowManagerService.IsSecondaryView)
                {
                    await WindowManagerService.ShowChatInMainWindowAsync(userId);
                    return;
                }

                var shell = MainPage.Current;
                if (shell != null) shell.ShowChat(userId);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialProfileView: could not open the chat", ex);
            }
        }

        private void SocialFollowService_Changed(object sender, SocialFollowChangedEventArgs e)
        {
            Dispatcher.RunGuarded("SocialProfileView: could not show a follow change", () => ApplyFollowChange(e.User));
        }

        private void ApplyFollowChange(SocialUserDetail updated)
        {
            if (_released || _detail == null) return;

            if (updated != null && string.Equals(updated.User.Id, _detail.User.Id, StringComparison.Ordinal))
            {
                _detail = updated;
                Details.PaintRelation(updated);
                UpdateDetailsVisibility();
            }

            UpdateFollowButtons();
        }

        private void UpdateFollowButtons()
        {
            UpdateMessageButtons();

            var state = SocialFollowService.StateOf(_detail);
            if (state == SocialFollowState.None)
            {
                FollowButton.Visibility = Visibility.Collapsed;
                CompactFollowButton.Visibility = Visibility.Collapsed;
                return;
            }

            var label = SocialFollowService.LabelFor(state);
            FollowText.Text = label;
            CompactFollowText.Text = label;

            if (SocialFollowService.IsEmphasised(state))
            {
                object style;
                if (Resources.TryGetValue("FollowAccentButtonStyle", out style)) FollowButton.Style = style as Style;
            }
            else
            {
                FollowButton.ClearValue(StyleProperty);
            }

            FollowButton.IsEnabled = !_followBusy;
            CompactFollowButton.IsEnabled = !_followBusy;
            FollowButton.Visibility = Visibility.Visible;
            CompactFollowButton.Visibility = Visibility.Visible;
        }

        private async void FollowButton_Click(object sender, RoutedEventArgs e)
        {
            if (_followBusy || _detail == null || _released) return;

            _followBusy = true;
            try
            {
                UpdateFollowButtons();

                var result = await SocialFollowService.ToggleWithFeedbackAsync(this, _detail);
                if (result.Updated != null) ApplyFollowChange(result.Updated);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialProfileView: follow action failed", ex);
            }
            finally
            {
                _followBusy = false;
                try
                {
                    if (!IsReleased) UpdateFollowButtons();
                }
                catch (Exception ex)
                {
                    AppLog.Error("SocialProfileView: could not restore the follow button", ex);
                }
            }
        }

        private void MoreButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var fallback = _handle == null ? null : SocialLinks.InstanceUrl("/" + _handle);
                var menu = _detail != null && !IsUnavailable(_detail)
                           ? SocialMenus.BuildForProfile(_detail, fallback, this)
                           : SocialMenus.BuildForUser(User, fallback, this);
                SocialMenus.ShowAt(menu, MoreButton, null);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialProfileView: could not show the profile menu", ex);
            }
        }
    }
}
