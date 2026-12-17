using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Fort.ind_UWP
{
    public sealed partial class SocialEditHistoryView : UserControl
    {
        private readonly SocialNote _note;

        private bool _requested;

        private const double FlyoutSurroundings = 28;

        private SocialEditHistoryView(SocialNote note)
        {
            _note = note;
            InitializeComponent();
            Width = WindowFit.Width(Width, FlyoutSurroundings);
        }

        public static void ShowAt(FrameworkElement anchor, SocialNoteItem item)
        {
            if (anchor == null || item == null || item.Note == null || string.IsNullOrEmpty(item.Note.Id)) return;

            try
            {
                var flyout = new Flyout
                {
                    Content = new SocialEditHistoryView(item.Note),
                    Placement = FlyoutPlacementMode.Bottom
                };
                flyout.ShowAt(anchor);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialEditHistoryView: could not open the edit history", ex);
            }
        }

        private async void SocialEditHistoryView_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_requested) return;
                _requested = true;

                await LoadAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialEditHistoryView: could not load the edit history", ex);
                ShowStatus("SocialEditHistoryFailed");
            }
        }

        private async Task LoadAsync()
        {
            var result = await SocialContentService.FetchNoteVersionsAsync(_note.Id, CancellationToken.None);
            StopLoading();

            if (result.Status != SocialApiStatus.Ok || result.Value == null)
            {
                ShowStatus("SocialEditHistoryFailed");
                return;
            }

            var versions = new List<SocialNoteVersion> { SocialNoteVersion.Current(_note) };
            versions.AddRange(result.Value);
            VersionsList.ItemsSource = versions;

            if (result.Value.Count == 0) ShowStatus("SocialEditHistoryNone");
        }

        private void StopLoading()
        {
            LoadingRing.IsActive = false;
            LoadingRing.Visibility = Visibility.Collapsed;
        }

        private void ShowStatus(string key)
        {
            StopLoading();
            StatusText.Text = LocalizedStrings.Get(key);
            StatusText.Visibility = Visibility.Visible;
        }
    }
}
