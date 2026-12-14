using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public sealed class SocialChatSearchResult
    {
        private const int AvatarDecodeSize = 64;

        private readonly string _account;

        private ImageSource _avatar;

        private bool _avatarCreated;

        public SocialChatSearchResult(SocialChatMessage message, string account)
        {
            Message = message;
            _account = account;
            Other = message.IsRoomMessage ? null : message.OtherUser(account);
            Room = message.IsRoomMessage ? message.ToRoom ?? SocialChatService.RoomFor(message.ToRoomId) : null;
            TimeText = RelativeTime.Short(message.CreatedAt, DateTimeOffset.Now);
        }

        public SocialChatMessage Message { get; private set; }

        public SocialUser Other { get; private set; }

        public SocialChatRoom Room { get; private set; }

        public bool IsRoom
        {
            get { return Message.IsRoomMessage; }
        }

        public string ChatName
        {
            get
            {
                if (IsRoom) return Room == null ? LocalizedStrings.Get("SocialChatRoomUnnamed") : Room.DisplayName;
                return Other == null ? "" : MfmText.PlainName(SocialNoteItem.DisplayNameOf(Other));
            }
        }

        public string Snippet
        {
            get
            {
                var body = SocialChatToasts.BodyFor(Message);
                if (Message.IsFrom(_account)) return LocalizedStrings.Format("SocialChatPreviewMineFormat", body);
                if (!IsRoom) return body;

                var sender = Message.FromUser == null ? null : MfmText.PlainName(SocialNoteItem.DisplayNameOf(Message.FromUser));
                return string.IsNullOrWhiteSpace(sender) ? body : LocalizedStrings.Format("SocialChatRoomPreviewFormat", sender, body);
            }
        }

        public string TimeText { get; private set; }

        public Visibility AvatarVisibility
        {
            get { return IsRoom ? Visibility.Collapsed : Visibility.Visible; }
        }

        public Visibility RoomPlateVisibility
        {
            get { return IsRoom ? Visibility.Visible : Visibility.Collapsed; }
        }

        public ImageSource Avatar
        {
            get
            {
                if (_avatarCreated) return _avatar;
                _avatarCreated = true;

                var uri = Other == null ? null : WebLauncher.TryCreateFetchUri(Other.AvatarUrl);
                _avatar = uri == null ? null : RemoteImage.Load(uri, AvatarDecodeSize, AvatarDecodeSize);
                return _avatar;
            }
        }

        public string AutomationName
        {
            get
            {
                var name = IsRoom ? LocalizedStrings.Format("SocialChatRoomAutomationNameFormat", ChatName) : ChatName;
                return LocalizedStrings.Format("SocialChatRowAutomationFormat", name, Snippet, TimeText ?? "");
            }
        }

        public SocialChatArgs Args
        {
            get
            {
                var args = IsRoom
                           ? SocialChatArgs.ForRoom(_account, Message.ToRoomId, Room)
                           : new SocialChatArgs(_account, Message.OtherUserId(_account), Other);
                return args.WithFocus(Message.Id);
            }
        }
    }
}
