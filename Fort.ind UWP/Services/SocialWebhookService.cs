using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Security.Cryptography;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Fort.ind_UWP
{
    public static class SocialWebhookService
    {
        public const int NameMaxLength = 100;

        public const int UrlMaxLength = 1024;

        public const int SecretMaxLength = 1024;

        private const uint GeneratedSecretBytes = 24;

        private static readonly string[] s_offeredEvents = { "follow", "followed", "unfollow", "note", "reply", "renote", "mention" };

        public static IReadOnlyList<string> OfferedEvents
        {
            get { return s_offeredEvents; }
        }

        public static string EventLabel(string eventName)
        {
            return LocalizedStrings.Get("SocialWebhookEvent" + KeyPart(eventName));
        }

        public static string EventShortName(string eventName)
        {
            var text = LocalizedStrings.Get("SocialWebhookEventShort" + KeyPart(eventName));
            return string.IsNullOrEmpty(text) ? eventName : text;
        }

        private static string KeyPart(string eventName)
        {
            if (string.IsNullOrEmpty(eventName)) return "";
            return char.ToUpperInvariant(eventName[0]) + eventName.Substring(1);
        }

        public static string GenerateSecret()
        {
            var text = CryptographicBuffer.EncodeToBase64String(CryptographicBuffer.GenerateRandom(GeneratedSecretBytes));
            return text.Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialWebhook>>> FetchAsync(CancellationToken cancellationToken)
        {
            if (!SocialPermissions.Has(SocialPermissions.ReadAccount))
            {
                return SocialApiResult<IReadOnlyList<SocialWebhook>>.Failed(SocialApiStatus.PermissionDenied);
            }

            var token = await MisskeyAuthService.TryGetTokenAsync();
            var result = await SocialApiService.GetWebhooksAsync(token, cancellationToken);
            if (result.Status == SocialApiStatus.PermissionDenied) SocialPermissions.Forget(SocialPermissions.ReadAccount);
            return result;
        }

        public static async Task<bool> EditAsync(UIElement owner, SocialWebhook existing)
        {
            if (!await SocialPermissions.EnsureAsync(owner, SocialPermissions.WriteAccount, SocialSignInPrompt.Webhooks)) return false;

            var editor = new Editor(existing);
            await DialogService.ShowAsync(owner, editor.Dialog);

            if (editor.NeedsSignIn)
            {
                await SocialPermissions.OfferSignInAsync(owner, SocialSignInPrompt.Webhooks);
            }
            else if (editor.Gone)
            {
                await DialogService.ShowMessageAsync(owner,
                                                     LocalizedStrings.Get("SocialWebhookGoneTitle"),
                                                     LocalizedStrings.Get("SocialWebhookGoneBody"),
                                                     LocalizedStrings.Get("DialogOk"));
            }

            return editor.Saved || editor.Gone;
        }

        private static async Task<SocialApiResult<bool>> SaveAsync(SocialWebhook existing, Editor editor)
        {
            var token = await MisskeyAuthService.TryGetTokenAsync();
            var events = editor.CheckedEvents();
            if (existing == null)
            {
                return await SocialApiService.CreateWebhookAsync(token, editor.Name, editor.Url, editor.Secret, events, CancellationToken.None);
            }

            var kept = existing.Events.Where(value => !s_offeredEvents.Contains(value)).ToList();
            return await SocialApiService.UpdateWebhookAsync(token, existing.Id, editor.Name, editor.Url, editor.Secret,
                                                             events.Concat(kept).ToList(), editor.IsActive, CancellationToken.None);
        }

        private static string ErrorText(SocialApiResult<bool> result)
        {
            if (string.Equals(result.ErrorCode, "TOO_MANY_WEBHOOKS", StringComparison.Ordinal))
            {
                var limit = SocialPolicies.Current.WebhookLimit;
                return limit.HasValue
                       ? LocalizedStrings.Format("SocialWebhookTooManyFormat", limit.GetValueOrDefault())
                       : LocalizedStrings.Get("SocialWebhookTooMany");
            }

            if (string.Equals(result.ErrorCode, "INVALID_PARAM", StringComparison.Ordinal)) return LocalizedStrings.Get("SocialWebhookInvalid");

            return LocalizedStrings.Get(SocialApiService.ConnectionMessageKey(result.Status) ?? "SocialWebhookSaveFailed");
        }

        public static async Task<bool> SetActiveAsync(UIElement owner, SocialWebhook webhook, bool active)
        {
            if (webhook == null) return false;
            if (!await SocialPermissions.EnsureAsync(owner, SocialPermissions.WriteAccount, SocialSignInPrompt.Webhooks)) return false;

            var token = await MisskeyAuthService.TryGetTokenAsync();
            var result = await SocialApiService.UpdateWebhookAsync(token, webhook.Id, null, null, null, null, active, CancellationToken.None);
            if (result.Status == SocialApiStatus.Ok) return true;

            if (result.Status == SocialApiStatus.PermissionDenied)
            {
                await SocialPermissions.HandleDeniedAsync(owner, SocialPermissions.WriteAccount, SocialSignInPrompt.Webhooks);
                return false;
            }

            await DialogService.ShowMessageAsync(owner,
                                                 LocalizedStrings.Format(active ? "SocialWebhookResumeFailedTitleFormat" : "SocialWebhookPauseFailedTitleFormat", webhook.Name),
                                                 LocalizedStrings.Get(SocialApiService.ConnectionMessageKey(result.Status) ?? "SocialWebhookSaveFailed"),
                                                 LocalizedStrings.Get("DialogOk"));
            return false;
        }

        public static async Task<bool> DeleteAsync(UIElement owner, SocialWebhook webhook)
        {
            if (webhook == null) return false;
            if (!await SocialPermissions.EnsureAsync(owner, SocialPermissions.WriteAccount, SocialSignInPrompt.Webhooks)) return false;

            var confirmed = await DialogService.ShowConfirmAsync(owner,
                                                                 LocalizedStrings.Format("SocialWebhookDeleteTitleFormat", webhook.Name),
                                                                 LocalizedStrings.Format("SocialWebhookDeleteBodyFormat", webhook.Url),
                                                                 LocalizedStrings.Get("SocialWebhookDeleteConfirm"),
                                                                 LocalizedStrings.Get("DialogCancel"),
                                                                 ContentDialogButton.Close);
            if (!confirmed) return false;

            var token = await MisskeyAuthService.TryGetTokenAsync();
            var result = await SocialApiService.DeleteWebhookAsync(token, webhook.Id, CancellationToken.None);
            if (result.Status == SocialApiStatus.Ok || string.Equals(result.ErrorCode, "NO_SUCH_WEBHOOK", StringComparison.Ordinal)) return true;

            if (result.Status == SocialApiStatus.PermissionDenied)
            {
                await SocialPermissions.HandleDeniedAsync(owner, SocialPermissions.WriteAccount, SocialSignInPrompt.Webhooks);
                return false;
            }

            await DialogService.ShowMessageAsync(owner,
                                                 LocalizedStrings.Format("SocialWebhookDeleteFailedTitleFormat", webhook.Name),
                                                 LocalizedStrings.Get(SocialApiService.ConnectionMessageKey(result.Status) ?? "SocialWebhookDeleteFailedBody"),
                                                 LocalizedStrings.Get("DialogOk"));
            return false;
        }

        private sealed class Editor
        {
            private readonly SocialWebhook _existing;

            private readonly TextBox _nameBox;

            private readonly TextBox _urlBox;

            private readonly PasswordBox _secretBox;

            private readonly Button _generateButton;

            private readonly List<CheckBox> _eventBoxes = new List<CheckBox>();

            private readonly ToggleSwitch _activeSwitch;

            private readonly TextBlock _urlHint;

            private readonly TextBlock _eventsHint;

            private readonly TextBlock _errorText;

            private bool _busy;

            public Editor(SocialWebhook existing)
            {
                _existing = existing;

                _nameBox = new TextBox
                {
                    Header = LocalizedStrings.Get("SocialWebhookNameHeader"),
                    MaxLength = NameMaxLength,
                    Text = existing == null ? "" : existing.Name
                };

                _urlBox = new TextBox
                {
                    Header = LocalizedStrings.Get("SocialWebhookUrlHeader"),
                    MaxLength = UrlMaxLength,
                    PlaceholderText = LocalizedStrings.Get("SocialWebhookUrlPlaceholder"),
                    Text = existing == null ? "" : existing.Url,
                    Margin = new Thickness(0, 12, 0, 0)
                };
                var scope = new InputScope();
                scope.Names.Add(new InputScopeName(InputScopeNameValue.Url));
                _urlBox.InputScope = scope;

                _urlHint = Caption("SocialWebhookUrlHint");

                _secretBox = new PasswordBox
                {
                    Header = LocalizedStrings.Get("SocialWebhookSecretHeader"),
                    MaxLength = SecretMaxLength,
                    Password = existing == null ? "" : existing.Secret
                };

                _generateButton = new Button
                {
                    Content = LocalizedStrings.Get("SocialWebhookGenerateButton"),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(8, 0, 0, 0)
                };
                _generateButton.Click += (sender, args) => _secretBox.Password = GenerateSecret();

                var secretRow = new Grid { Margin = new Thickness(0, 12, 0, 0) };
                secretRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                secretRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                secretRow.Children.Add(_secretBox);
                Grid.SetColumn(_generateButton, 1);
                secretRow.Children.Add(_generateButton);

                var secretCaption = Caption("SocialWebhookSecretCaption");
                secretCaption.Visibility = Visibility.Visible;

                var eventsHeading = new TextBlock
                {
                    Text = LocalizedStrings.Get("SocialWebhookEventsHeading"),
                    Style = SocialNoteView.StyleOf("BaseTextBlockStyle"),
                    Margin = new Thickness(0, 16, 0, 4)
                };

                var panel = new StackPanel { MinWidth = 320 };
                panel.Children.Add(_nameBox);
                panel.Children.Add(_urlBox);
                panel.Children.Add(_urlHint);
                panel.Children.Add(secretRow);
                panel.Children.Add(secretCaption);
                panel.Children.Add(eventsHeading);

                foreach (var eventName in s_offeredEvents)
                {
                    var box = new CheckBox
                    {
                        Content = EventLabel(eventName),
                        Tag = eventName,
                        IsChecked = existing != null && existing.Events.Contains(eventName)
                    };
                    box.Checked += (sender, args) => Validate();
                    box.Unchecked += (sender, args) => Validate();
                    _eventBoxes.Add(box);
                    panel.Children.Add(box);
                }

                _eventsHint = Caption("SocialWebhookEventsHint");
                panel.Children.Add(_eventsHint);

                if (existing != null)
                {
                    _activeSwitch = new ToggleSwitch
                    {
                        Header = LocalizedStrings.Get("SocialWebhookActiveHeader"),
                        IsOn = existing.IsActive,
                        Margin = new Thickness(0, 16, 0, 0)
                    };
                    panel.Children.Add(_activeSwitch);
                }

                _errorText = new TextBlock
                {
                    Style = SocialNoteView.StyleOf("BodyTextBlockStyle"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 16, 0, 0),
                    Visibility = Visibility.Collapsed
                };
                Windows.UI.Xaml.Automation.AutomationProperties.SetLiveSetting(_errorText, Windows.UI.Xaml.Automation.Peers.AutomationLiveSetting.Assertive);
                panel.Children.Add(_errorText);

                _nameBox.TextChanged += (sender, args) => Validate();
                _urlBox.TextChanged += (sender, args) => Validate();

                Dialog = new ContentDialog
                {
                    Title = LocalizedStrings.Get(existing == null ? "SocialWebhookAddTitle" : "SocialWebhookEditTitle"),
                    Content = panel,
                    PrimaryButtonText = LocalizedStrings.Get(existing == null ? "SocialWebhookAddConfirm" : "SocialWebhookSave"),
                    CloseButtonText = LocalizedStrings.Get("DialogCancel"),
                    DefaultButton = ContentDialogButton.Primary
                };
                Dialog.PrimaryButtonClick += Dialog_PrimaryButtonClick;

                Validate();
            }

            public ContentDialog Dialog { get; private set; }

            public bool Saved { get; private set; }

            public bool NeedsSignIn { get; private set; }

            public bool Gone { get; private set; }

            private async void Dialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
            {
                var deferral = args.GetDeferral();
                try
                {
                    SetBusy(true);
                    var result = await SaveAsync(_existing, this);
                    if (result.Status == SocialApiStatus.Ok)
                    {
                        Saved = true;
                        return;
                    }

                    if (result.Status == SocialApiStatus.PermissionDenied)
                    {
                        SocialPermissions.Forget(SocialPermissions.WriteAccount);
                        NeedsSignIn = true;
                        return;
                    }

                    if (string.Equals(result.ErrorCode, "NO_SUCH_WEBHOOK", StringComparison.Ordinal))
                    {
                        Gone = true;
                        return;
                    }

                    args.Cancel = true;
                    ShowError(ErrorText(result));
                }
                catch (Exception ex)
                {
                    AppLog.Error("SocialWebhookService: could not save the webhook", ex);
                    args.Cancel = true;
                    ShowError(LocalizedStrings.Get("SocialWebhookSaveFailed"));
                }
                finally
                {
                    SetBusy(false);
                    deferral.Complete();
                }
            }

            public string Name
            {
                get { return (_nameBox.Text ?? "").Trim(); }
            }

            public string Url
            {
                get { return (_urlBox.Text ?? "").Trim(); }
            }

            public string Secret
            {
                get { return _secretBox.Password ?? ""; }
            }

            public bool? IsActive
            {
                get { return _activeSwitch == null ? (bool?)null : _activeSwitch.IsOn; }
            }

            public IReadOnlyList<string> CheckedEvents()
            {
                return _eventBoxes.Where(box => box.IsChecked.GetValueOrDefault()).Select(box => (string)box.Tag).ToList();
            }

            public void SetBusy(bool busy)
            {
                _busy = busy;
                _nameBox.IsEnabled = !busy;
                _urlBox.IsEnabled = !busy;
                _secretBox.IsEnabled = !busy;
                _generateButton.IsEnabled = !busy;
                foreach (var box in _eventBoxes) box.IsEnabled = !busy;
                if (_activeSwitch != null) _activeSwitch.IsEnabled = !busy;
                if (busy) _errorText.Visibility = Visibility.Collapsed;
                Validate();
            }

            public void ShowError(string text)
            {
                _errorText.Text = text ?? "";
                _errorText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            }

            private void Validate()
            {
                var url = Url;
                var urlValid = url.Length > 0 && WebLauncher.TryCreateWebUri(url) != null;
                var anyEvent = _eventBoxes.Any(box => box.IsChecked.GetValueOrDefault());

                _urlHint.Visibility = url.Length > 0 && !urlValid ? Visibility.Visible : Visibility.Collapsed;
                _eventsHint.Visibility = anyEvent ? Visibility.Collapsed : Visibility.Visible;

                if (Dialog != null) Dialog.IsPrimaryButtonEnabled = !_busy && Name.Length > 0 && urlValid && anyEvent;
            }

            private static TextBlock Caption(string key)
            {
                return new TextBlock
                {
                    Text = LocalizedStrings.Get(key),
                    Style = SocialNoteView.StyleOf("CaptionTextBlockStyle"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 0),
                    Visibility = Visibility.Collapsed
                };
            }
        }
    }
}
