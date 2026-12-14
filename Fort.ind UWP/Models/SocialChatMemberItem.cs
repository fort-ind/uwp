using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public sealed class SocialChatMemberItem
    {
        private const int AvatarDecodeSize = 32;

        private ImageSource _avatar;

        public SocialChatMemberItem(SocialUser user, bool isOwner)
        {
            User = user;
            IsOwner = isOwner;
        }

        public SocialChatMemberItem(SocialUser user, DateTimeOffset invitedAt)
        {
            User = user;
            InvitedAt = invitedAt;
        }

        public DateTimeOffset? InvitedAt { get; private set; }

        public string InvitedText
        {
            get
            {
                return InvitedAt.HasValue
                       ? LocalizedStrings.Format("SocialChatRoomInvitedWhenFormat", RelativeTime.Short(InvitedAt.GetValueOrDefault(), DateTimeOffset.Now))
                       : "";
            }
        }

        public Visibility InvitedVisibility
        {
            get { return InvitedAt.HasValue ? Visibility.Visible : Visibility.Collapsed; }
        }

        public SocialUser User { get; private set; }

        public bool IsOwner { get; private set; }

        public string PlainName
        {
            get { return MfmText.PlainName(SocialNoteItem.DisplayNameOf(User)); }
        }

        public string Handle
        {
            get { return User == null ? "" : User.Handle; }
        }

        public Visibility OwnerVisibility
        {
            get { return IsOwner ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string AutomationName
        {
            get
            {
                if (InvitedAt.HasValue)
                {
                    return LocalizedStrings.Format("SocialChatRoomInvitedAutomationFormat", PlainName, Handle, InvitedText);
                }

                return LocalizedStrings.Format(IsOwner ? "SocialChatRoomOwnerAutomationFormat" : "SocialChatRoomMemberAutomationFormat",
                                               PlainName, Handle);
            }
        }

        public ImageSource Avatar
        {
            get
            {
                if (_avatar != null) return _avatar;

                var uri = WebLauncher.TryCreateFetchUri(User == null ? null : User.AvatarUrl);
                if (uri == null) return null;

                _avatar = RemoteImage.Load(uri, AvatarDecodeSize, AvatarDecodeSize);
                return _avatar;
            }
        }
    }
}
