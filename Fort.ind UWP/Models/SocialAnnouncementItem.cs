using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public sealed class SocialAnnouncementItem
    {
        private const int ImageDecodeWidth = 640;

        private ImageSource _image;

        private bool _imageCreated;

        public SocialAnnouncementItem(SocialAnnouncement announcement)
        {
            Announcement = announcement;
            ImageUri = WebLauncher.TryCreateFetchUri(announcement.ImageUrl);

            var date = RelativeTime.FormatDate(announcement.CreatedAt);
            var edited = announcement.UpdatedAt > announcement.CreatedAt;
            DateText = edited
                       ? LocalizedStrings.Format("SocialAnnouncementEditedDateFormat", date, RelativeTime.FormatDate(announcement.UpdatedAt))
                       : date;
            if (announcement.IsForYou) DateText = LocalizedStrings.Format("SocialAnnouncementForYouFormat", DateText);
        }

        public SocialAnnouncement Announcement { get; private set; }

        public string PagingId
        {
            get { return Announcement.Id; }
        }

        public string Title
        {
            get { return Announcement.Title; }
        }

        public string Text
        {
            get { return Announcement.Text; }
        }

        public string DateText { get; private set; }

        public Uri ImageUri { get; private set; }

        public string Glyph
        {
            get
            {
                switch (Announcement.Icon)
                {
                    case "warning": return "\uE7BA";
                    case "error": return "\uEA39";
                    case "success": return "\uE930";
                    default: return "\uE946";
                }
            }
        }

        public string KindName
        {
            get
            {
                switch (Announcement.Icon)
                {
                    case "warning": return LocalizedStrings.Get("SocialAnnouncementKindWarning");
                    case "error": return LocalizedStrings.Get("SocialAnnouncementKindError");
                    case "success": return LocalizedStrings.Get("SocialAnnouncementKindSuccess");
                    default: return LocalizedStrings.Get("SocialAnnouncementKindInfo");
                }
            }
        }

        public Visibility TitleVisibility
        {
            get { return string.IsNullOrEmpty(Title) ? Visibility.Collapsed : Visibility.Visible; }
        }

        public Visibility TextVisibility
        {
            get { return string.IsNullOrEmpty(Text) ? Visibility.Collapsed : Visibility.Visible; }
        }

        public Visibility ImageVisibility
        {
            get { return ImageUri == null ? Visibility.Collapsed : Visibility.Visible; }
        }

        public ImageSource Image
        {
            get
            {
                if (_imageCreated) return _image;
                _imageCreated = true;
                _image = ImageUri == null ? null : RemoteImage.Load(ImageUri, ImageDecodeWidth, 0);
                return _image;
            }
        }

        public string AutomationName
        {
            get
            {
                return LocalizedStrings.Format("SocialAnnouncementAutomationFormat", KindName,
                                               string.IsNullOrEmpty(Title) ? Text : Title, DateText);
            }
        }
    }
}
