using System.Collections.Generic;
using System.Linq;
using Windows.UI.Xaml.Controls;
using WinUI = Microsoft.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    internal sealed class PhoneShellMenu : ShellMenu
    {
        private readonly WinUI.NavigationView _view;

        public PhoneShellMenu(WinUI.NavigationView view)
        {
            _view = view;
        }

        public override Control View
        {
            get { return _view; }
        }

        public override object Header
        {
            set
            {
                var category = value as SettingsCategory;
                _view.Header = category == null ? value : category.Title;
            }
        }

        public override bool IsPaneOpen
        {
            get { return _view.IsPaneOpen; }
            set { _view.IsPaneOpen = value; }
        }

        public override bool IsExpanded
        {
            get { return _view.DisplayMode == WinUI.NavigationViewDisplayMode.Expanded; }
        }

        public override IEnumerable<ContentControl> Items
        {
            get { return _view.MenuItems.OfType<WinUI.NavigationViewItem>(); }
        }

        public bool IsSelecting { get; private set; }

        public override void Select(ContentControl item)
        {
            SelectQuietly(item);
        }

        public override void SelectSettings()
        {
            SelectQuietly(_view.SettingsItem);
        }

        private void SelectQuietly(object item)
        {
            IsSelecting = true;
            try
            {
                _view.SelectedItem = item;
            }
            finally
            {
                IsSelecting = false;
            }
        }

        public override void SetIcon(ContentControl item, IconElement icon)
        {
            var navItem = item as WinUI.NavigationViewItem;
            if (navItem != null) navItem.Icon = icon;
        }
    }
}
