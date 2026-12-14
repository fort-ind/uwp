using System;
using System.Linq;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed class SocialWebhookItem : BindableBase
    {
        private SocialWebhook _webhook;

        public SocialWebhookItem(SocialWebhook webhook)
        {
            _webhook = webhook;
        }

        public SocialWebhook Webhook
        {
            get { return _webhook; }
            set
            {
                if (SetProperty(ref _webhook, value))
                {
                    OnPropertyChanged("IsActive");
                    OnPropertyChanged("StatusText");
                    OnPropertyChanged("FailedVisibility");
                    OnPropertyChanged("AutomationName");
                }
            }
        }

        public string Name
        {
            get { return _webhook.Name; }
        }

        public string Url
        {
            get { return _webhook.Url; }
        }

        public bool IsActive
        {
            get { return _webhook.IsActive; }
        }

        public string EventsText
        {
            get
            {
                if (_webhook.Events.Count == 0) return LocalizedStrings.Get("SocialWebhookSendsNothing");

                var names = _webhook.Events.Select(SocialWebhookService.EventShortName);
                return LocalizedStrings.Format("SocialWebhookSendsFormat", string.Join(LocalizedStrings.Get("SocialWebhookListSeparator"), names));
            }
        }

        public string StatusText
        {
            get
            {
                string delivery;
                if (!_webhook.HasSent)
                {
                    delivery = LocalizedStrings.Get("SocialWebhookNeverSent");
                }
                else
                {
                    var when = RelativeTime.Short(_webhook.LatestSentAt.GetValueOrDefault(), DateTimeOffset.Now);
                    var status = _webhook.LatestStatus.HasValue ? _webhook.LatestStatus.GetValueOrDefault().ToString() : "?";
                    delivery = LocalizedStrings.Format(_webhook.LastFailed ? "SocialWebhookFailedFormat" : "SocialWebhookSentFormat", when, status);
                }

                return _webhook.IsActive ? delivery : LocalizedStrings.Format("SocialWebhookPausedFormat", delivery);
            }
        }

        public Visibility FailedVisibility
        {
            get { return _webhook.LastFailed ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string AutomationName
        {
            get { return LocalizedStrings.Format("SocialWebhookRowAutomationFormat", Name, Url, EventsText, StatusText); }
        }

        public string ActiveAutomationName
        {
            get { return LocalizedStrings.Format("SocialWebhookActiveAutomationFormat", Name); }
        }

        public string EditAutomationName
        {
            get { return LocalizedStrings.Format("SocialWebhookEditAutomationFormat", Name); }
        }

        public string DeleteAutomationName
        {
            get { return LocalizedStrings.Format("SocialWebhookDeleteAutomationFormat", Name); }
        }
    }
}
