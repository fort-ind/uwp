using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI.Xaml.Data;

namespace Fort.ind_UWP
{
    public interface ISocialFeedEntry
    {
        string PagingId { get; }
    }

    public interface ISocialFeedHead : INotifyPropertyChanged
    {
        bool HasDroppedHead { get; }
    }

    public interface ISocialFeedPaging : INotifyPropertyChanged
    {
        bool IsLoadingMore { get; }

        bool PagingFailed { get; }

        void RetryPaging();
    }

    public enum SocialFeedPaging
    {
        FullPage,
        NonEmpty
    }

    public sealed class SocialFeedCollection<T> : ObservableCollection<T>, ISupportIncrementalLoading, ISocialFeedHead, ISocialFeedPaging
        where T : class, ISocialFeedEntry
    {
        private static readonly PropertyChangedEventArgs s_hasDroppedHeadChanged = new PropertyChangedEventArgs(nameof(HasDroppedHead));

        private static readonly PropertyChangedEventArgs s_isLoadingMoreChanged = new PropertyChangedEventArgs(nameof(IsLoadingMore));

        private static readonly PropertyChangedEventArgs s_pagingFailedChanged = new PropertyChangedEventArgs(nameof(PagingFailed));

        private readonly Func<string, CancellationToken, Task<IReadOnlyList<T>>> _loadPageAfter;

        private readonly SocialFeedPaging _paging;

        private readonly bool _capped;

        private bool _hasDroppedHead;

        private bool _isLoadingMore;

        private bool _pagingFailed;

        private bool _loading;

        private int _generation;

        private int _firstPageCount;

        private int _failures;

        public SocialFeedCollection(Func<string, CancellationToken, Task<IReadOnlyList<T>>> loadPageAfter, SocialFeedPaging paging)
            : this(loadPageAfter, paging, false)
        {
        }

        public SocialFeedCollection(Func<string, CancellationToken, Task<IReadOnlyList<T>>> loadPageAfter, SocialFeedPaging paging,
                                    bool capped)
        {
            _loadPageAfter = loadPageAfter;
            _paging = paging;
            _capped = capped;
        }

        public bool HasMoreItems { get; private set; }

        public bool HasDroppedHead
        {
            get { return _hasDroppedHead; }
            private set
            {
                if (_hasDroppedHead == value) return;

                _hasDroppedHead = value;
                OnPropertyChanged(s_hasDroppedHeadChanged);
            }
        }

        public bool IsLoadingMore
        {
            get { return _isLoadingMore; }
            private set
            {
                if (_isLoadingMore == value) return;

                _isLoadingMore = value;
                OnPropertyChanged(s_isLoadingMoreChanged);
            }
        }

        public bool PagingFailed
        {
            get { return _pagingFailed; }
            private set
            {
                if (_pagingFailed == value) return;

                _pagingFailed = value;
                OnPropertyChanged(s_pagingFailedChanged);
            }
        }

        public void RetryPaging()
        {
            if (!PagingFailed) return;

            _failures = 0;
            PagingFailed = false;
            HasMoreItems = Count > 0;
        }

        public void ReplaceAll(IReadOnlyList<T> items, bool hasMore)
        {
            ReplaceItems(items, hasMore);
            HasDroppedHead = false;
        }

        private void ReplaceItems(IReadOnlyList<T> items, bool hasMore)
        {
            _generation++;
            _loading = false;
            _failures = 0;
            IsLoadingMore = false;
            PagingFailed = false;

            if (Count > 0) ClearItems();
            foreach (var item in items)
            {
                Add(item);
            }
            HasMoreItems = hasMore;
            _firstPageCount = items.Count;
        }

        public void InsertNewest(IReadOnlyList<T> newestFirst, Func<T, T, bool> staysAbove)
        {
            if (newestFirst == null || newestFirst.Count == 0) return;

            for (var i = newestFirst.Count - 1; i >= 0; i--)
            {
                var arriving = newestFirst[i];
                var index = 0;
                while (index < Count && staysAbove(this[index], arriving)) index++;
                Insert(index, arriving);
            }

            if (!_capped) return;

            var excess = Count - MemoryService.FeedCap;
            if (excess <= 0) return;

            _generation++;
            _loading = false;
            IsLoadingMore = false;
            for (var i = 0; i < excess; i++)
            {
                RemoveAt(Count - 1);
            }

            PagingFailed = false;
            HasMoreItems = true;
            _firstPageCount = Math.Min(_firstPageCount, Count);
        }

        public int RemoveWhere(Func<T, bool> predicate)
        {
            var removed = 0;
            for (var i = Count - 1; i >= 0; i--)
            {
                if (!predicate(this[i])) continue;

                RemoveAt(i);
                if (i < _firstPageCount) _firstPageCount--;
                removed++;
            }

            return removed;
        }

        public bool TrimToFirstPage()
        {
            var keep = Math.Max(_firstPageCount, Math.Min(Count, AppConstants.SocialFeedPageSize));
            if (Count <= keep) return false;

            var kept = new List<T>(keep);
            for (int i = 0; i < keep; i++)
            {
                kept.Add(this[i]);
            }

            ReplaceItems(kept, true);
            return true;
        }

        private void DropHeadPastCap()
        {
            if (!_capped) return;

            var excess = Count - MemoryService.FeedCap;
            if (excess <= 0) return;

            for (var i = 0; i < excess; i++)
            {
                RemoveAt(0);
            }

            _firstPageCount = Math.Min(Count, AppConstants.SocialFeedPageSize);
            HasDroppedHead = true;
        }

        public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
        {
            return AsyncInfo.Run(LoadMoreCoreAsync);
        }

        private async Task<LoadMoreItemsResult> LoadMoreCoreAsync(CancellationToken cancellationToken)
        {
            if (_loading || !HasMoreItems || Count == 0) return new LoadMoreItemsResult { Count = 0 };

            var generation = _generation;
            _loading = true;
            IsLoadingMore = true;
            try
            {
                var page = await TryLoadPageAsync(cancellationToken);
                if (generation != _generation) return new LoadMoreItemsResult { Count = 0 };

                if (page == null)
                {
                    await WaitBeforeRetryAsync(cancellationToken);
                    return new LoadMoreItemsResult { Count = 0 };
                }

                _failures = 0;
                if (page.Count == 0)
                {
                    HasMoreItems = false;
                    return new LoadMoreItemsResult { Count = 0 };
                }

                foreach (var item in page)
                {
                    Add(item);
                }
                DropHeadPastCap();

                HasMoreItems = _paging == SocialFeedPaging.NonEmpty || page.Count >= AppConstants.SocialFeedPageSize;
                return new LoadMoreItemsResult { Count = (uint)page.Count };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Debug.WriteLine("SocialFeedCollection: the list cancelled a load");
                return new LoadMoreItemsResult { Count = 0 };
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialFeedCollection: could not add a page", ex);
                if (generation == _generation)
                {
                    HasMoreItems = false;
                    PagingFailed = true;
                }
                return new LoadMoreItemsResult { Count = 0 };
            }
            finally
            {
                if (generation == _generation)
                {
                    _loading = false;
                    IsLoadingMore = false;
                }
            }
        }

        private async Task<IReadOnlyList<T>> TryLoadPageAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await _loadPageAfter(this[Count - 1].PagingId, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                AppLog.Error("SocialFeedCollection: could not load more", ex);
                return null;
            }
        }

        private async Task WaitBeforeRetryAsync(CancellationToken cancellationToken)
        {
            _failures++;
            if (_failures > AppConstants.SocialFeedRetryLimit)
            {
                AppLog.Warning($"SocialFeedCollection: stopped paging after {AppConstants.SocialFeedRetryLimit} retries");
                HasMoreItems = false;
                PagingFailed = true;
                return;
            }

            var delay = TimeSpan.FromSeconds(AppConstants.SocialFeedRetrySeconds << (_failures - 1));
            Debug.WriteLine($"SocialFeedCollection: a page failed; retrying in {delay.TotalSeconds} s");
            await Task.Delay(delay, cancellationToken);
        }
    }
}
