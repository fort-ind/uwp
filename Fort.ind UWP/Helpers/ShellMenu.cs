using System.Collections.Generic;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    internal abstract class ShellMenu
    {
        public abstract Control View { get; }

        public abstract object Header { set; }

        public abstract bool IsPaneOpen { get; set; }

        public abstract bool IsExpanded { get; }

        public abstract IEnumerable<ContentControl> Items { get; }

        public abstract void Select(ContentControl item);

        public abstract void SelectSettings();

        public abstract void SetIcon(ContentControl item, IconElement icon);
    }
}
