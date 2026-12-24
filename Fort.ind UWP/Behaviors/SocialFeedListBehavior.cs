using System;
using System.ComponentModel;
using Microsoft.Xaml.Interactivity;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed class SocialFeedListBehavior : Behavior<ListViewBase>
    {
        public static readonly DependencyProperty BackToNewestProperty =
            DependencyProperty.Register(nameof(BackToNewest), typeof(UIElement), typeof(SocialFeedListBehavior),
                                        new PropertyMetadata(null, OnBackToNewestChanged));

        public static readonly DependencyProperty PagingFooterProperty =
            DependencyProperty.Register(nameof(PagingFooter), typeof(SocialPagingFooter), typeof(SocialFeedListBehavior),
                                        new PropertyMetadata(null, OnPagingFooterChanged));

        private long _itemsSourceToken = -1;

        private INotifyPropertyChanged _watched;

        private ScrollViewer _scroller;

        public UIElement BackToNewest
        {
            get { return (UIElement)GetValue(BackToNewestProperty); }
            set { SetValue(BackToNewestProperty, value); }
        }

        public SocialPagingFooter PagingFooter
        {
            get { return (SocialPagingFooter)GetValue(PagingFooterProperty); }
            set { SetValue(PagingFooterProperty, value); }
        }

        protected override void OnAttached()
        {
            base.OnAttached();

            try
            {
                _itemsSourceToken = AssociatedObject.RegisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, OnItemsSourceChanged);
                AssociatedObject.Loaded += OnAssociatedObjectLoaded;

                Watch(AssociatedObject.ItemsSource);
                ApplyCacheLength();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialFeedListBehavior: Failed to attach", ex);
            }
        }

        protected override void OnDetaching()
        {
            try
            {
                AssociatedObject.Loaded -= OnAssociatedObjectLoaded;

                if (_itemsSourceToken >= 0)
                {
                    AssociatedObject.UnregisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, _itemsSourceToken);
                    _itemsSourceToken = -1;
                }

                Watch(null);
                FollowScrolling(null);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialFeedListBehavior: Failed to detach", ex);
            }

            base.OnDetaching();
        }

        private static void OnBackToNewestChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var behavior = sender as SocialFeedListBehavior;
            if (behavior != null) behavior.UpdateBackToNewest();
        }

        private static void OnPagingFooterChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var behavior = sender as SocialFeedListBehavior;
            if (behavior == null) return;

            var previous = e.OldValue as SocialPagingFooter;
            if (previous != null) previous.RetryRequested -= behavior.OnRetryRequested;

            var footer = e.NewValue as SocialPagingFooter;
            if (footer != null) footer.RetryRequested += behavior.OnRetryRequested;

            behavior.UpdatePagingFooter();
        }

        private void OnItemsSourceChanged(DependencyObject sender, DependencyProperty property)
        {
            try
            {
                Watch(AssociatedObject.ItemsSource);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialFeedListBehavior: Failed to follow the list's items", ex);
            }
        }

        private void OnAssociatedObjectLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                ApplyCacheLength();
                UpdateBackToNewest();
                UpdatePagingFooter();
                FollowScrolling(VisualTreeSearch.FindDescendant<ScrollViewer>(AssociatedObject));
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialFeedListBehavior: Failed to sync on load", ex);
            }
        }

        private void FollowScrolling(ScrollViewer scroller)
        {
            if (ReferenceEquals(scroller, _scroller)) return;

            if (_scroller != null) _scroller.ViewChanged -= OnViewChanged;
            _scroller = scroller;
            if (_scroller != null) _scroller.ViewChanged += OnViewChanged;
        }

        private static void OnViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            if (!e.IsIntermediate) PictureMemory.ReleaseSoon(PictureMemory.CollectionsAfterScroll);
        }

        private void Watch(object source)
        {
            if (_watched != null) _watched.PropertyChanged -= OnFeedPropertyChanged;

            _watched = source is ISocialFeedHead || source is ISocialFeedPaging ? (INotifyPropertyChanged)source : null;
            if (_watched != null) _watched.PropertyChanged += OnFeedPropertyChanged;

            UpdateBackToNewest();
            UpdatePagingFooter();
        }

        private void OnFeedPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            var name = e.PropertyName;
            var head = string.Equals(name, nameof(ISocialFeedHead.HasDroppedHead), StringComparison.Ordinal);
            var paging = string.Equals(name, nameof(ISocialFeedPaging.IsLoadingMore), StringComparison.Ordinal)
                         || string.Equals(name, nameof(ISocialFeedPaging.PagingFailed), StringComparison.Ordinal);
            if (!head && !paging) return;

            try
            {
                if (head) UpdateBackToNewest();
                else UpdatePagingFooter();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialFeedListBehavior: Failed to follow the feed's state", ex);
            }
        }

        private async void OnRetryRequested(object sender, EventArgs e)
        {
            try
            {
                var paging = _watched as ISocialFeedPaging;
                var list = AssociatedObject;
                if (paging == null || list == null) return;

                paging.RetryPaging();
                await list.LoadMoreItemsAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialFeedListBehavior: Failed to retry loading more", ex);
            }
        }

        private void UpdatePagingFooter()
        {
            var footer = PagingFooter;
            if (footer == null) return;

            var paging = _watched as ISocialFeedPaging;
            footer.Show(paging != null && paging.IsLoadingMore, paging != null && paging.PagingFailed);
        }

        private void UpdateBackToNewest()
        {
            var target = BackToNewest;
            if (target == null) return;

            var head = _watched as ISocialFeedHead;
            target.Visibility = head != null && head.HasDroppedHead ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ApplyCacheLength()
        {
            var panel = AssociatedObject == null ? null : AssociatedObject.ItemsPanelRoot as ItemsStackPanel;
            if (panel == null) return;

            var length = MemoryService.ListCacheLength;
            if (!panel.CacheLength.Equals(length)) panel.CacheLength = length;
        }
    }
}
