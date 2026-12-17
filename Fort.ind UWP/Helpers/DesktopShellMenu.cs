using System.Collections.Generic;
using System.Linq;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    internal sealed class DesktopShellMenu : ShellMenu
    {
        private readonly NavigationView _view;

        public DesktopShellMenu(NavigationView view)
        {
            _view = view;
        }

        public override Control View
        {
            get { return _view; }
        }

        public override object Header
        {
            set { _view.Header = value; }
        }

        public override bool IsPaneOpen
        {
            get { return _view.IsPaneOpen; }
            set { _view.IsPaneOpen = value; }
        }

        public override bool IsExpanded
        {
            get { return _view.DisplayMode == NavigationViewDisplayMode.Expanded; }
        }

        public override IEnumerable<ContentControl> Items
        {
            get { return _view.MenuItems.OfType<NavigationViewItem>(); }
        }

        public override void Select(ContentControl item)
        {
            _view.SelectedItem = item;
        }

        public override void SelectSettings()
        {
            _view.SelectedItem = _view.SettingsItem;
        }

        public override void SetIcon(ContentControl item, IconElement icon)
        {
            var navItem = item as NavigationViewItem;
            if (navItem != null) navItem.Icon = icon;
        }
    }
}
