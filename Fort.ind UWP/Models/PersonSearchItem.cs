using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public sealed class PersonSearchItem : SearchItem
    {
        private const int AvatarDecodeSize = 24;

        private readonly Uri _avatarUri;

        private ImageSource _avatar;

        private bool _avatarCreated;

        public PersonSearchItem(SocialUser user)
            : base(SocialNoteItem.DisplayNameOf(user), AppConstants.CategorySocial, AppConstants.NavigationSocial)
        {
            User = user;
            Category = SocialLinks.FormatHandle(user.Username, string.IsNullOrWhiteSpace(user.Host) ? MisskeyAuthService.InstanceHost : user.Host);
            Icon = "";
            _avatarUri = WebLauncher.TryCreateFetchUri(user.AvatarUrl);
        }

        public SocialUser User { get; private set; }

        public override ImageSource Avatar
        {
            get
            {
                if (_avatarCreated) return _avatar;
                _avatarCreated = true;

                if (_avatarUri != null) _avatar = RemoteImage.Load(_avatarUri, AvatarDecodeSize, AvatarDecodeSize);
                return _avatar;
            }
        }

        public override Visibility AvatarVisibility
        {
            get { return Visibility.Visible; }
        }
    }
}
