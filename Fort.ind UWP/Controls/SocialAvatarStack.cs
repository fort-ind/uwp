using System;
using System.Collections.Generic;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed class SocialAvatarStack : UserControl
    {
        private const int MaxShown = 5;

        private const double AvatarSize = 24;

        private const double Gap = 4;

        public static readonly DependencyProperty PeopleProperty =
            DependencyProperty.Register("People", typeof(object), typeof(SocialAvatarStack), new PropertyMetadata(null, OnPeopleChanged));

        private readonly Grid _root = new Grid();

        public SocialAvatarStack()
        {
            Height = AvatarSize;
            IsTabStop = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
            Content = _root;
        }

        public object People
        {
            get { return GetValue(PeopleProperty); }
            set { SetValue(PeopleProperty, value); }
        }

        private static void OnPeopleChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var stack = sender as SocialAvatarStack;
            if (stack == null) return;

            try
            {
                stack.Rebuild(e.NewValue as IReadOnlyList<SocialUser>);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialAvatarStack: could not draw the avatars", ex);
            }
        }

        private void Rebuild(IReadOnlyList<SocialUser> people)
        {
            _root.Children.Clear();
            var shown = people == null ? 0 : Math.Min(people.Count, MaxShown);
            Width = shown == 0 ? 0 : shown * AvatarSize + (shown - 1) * Gap;
            if (shown == 0) return;

            for (var index = 0; index < shown; index++)
            {
                var person = people[index];
                var avatarUri = WebLauncher.TryCreateFetchUri(person.AvatarUrl);
                var picture = new PersonPicture
                {
                    Width = AvatarSize,
                    Height = AvatarSize,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(index * (AvatarSize + Gap), 0, 0, 0),
                    DisplayName = person.DisplayName ?? "",
                    ProfilePicture = avatarUri == null ? null : RemoteImage.Load(avatarUri, (int)AvatarSize, (int)AvatarSize),
                    IsTabStop = false
                };
                AutomationProperties.SetAccessibilityView(picture, AccessibilityView.Raw);
                _root.Children.Add(picture);
            }
        }
    }
}
