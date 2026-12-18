using System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage
    {
        private void PhoneSearchButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                PhoneSearchBar.Visibility = Visibility.Visible;
                PhoneSearchBar.UpdateLayout();
                NavSearchBox.Focus(FocusState.Pointer);
                TouchKeyboard.Show();
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not open the search", ex);
            }
        }

        private void PhoneSearchCloseButton_Click(object sender, RoutedEventArgs e)
        {
            ClosePhoneSearch();
        }

        private async void PhoneSearchBar_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => { });
                if (!PhoneSearchBar.IsShown() || !string.IsNullOrEmpty(NavSearchBox.Text)) return;

                var focused = FocusManager.GetFocusedElement() as DependencyObject;
                if (focused == null || VisualTreeSearch.IsDescendantOf(focused, PhoneSearchBar)) return;

                HidePhoneSearch();
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not put the search away", ex);
            }
        }

        private bool ClosePhoneSearch()
        {
            if (PhoneSearchBar == null || !PhoneSearchBar.IsShown()) return false;

            FocusContentRegion();
            HidePhoneSearch();
            return true;
        }

        private void HidePhoneSearch()
        {
            _searchDebounce.Cancel();
            PhoneSearchBar.Visibility = Visibility.Collapsed;
            NavSearchBox.Text = "";
            NavSearchBox.ItemsSource = null;
        }
    }
}
