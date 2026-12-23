using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Networking.Connectivity;

namespace Fort.ind_UWP
{
    internal sealed class SocialStreamKeeper
    {
        private static readonly TimeSpan MinimumReconnectDelay = TimeSpan.FromSeconds(10);

        private static readonly TimeSpan MaximumReconnectDelay = TimeSpan.FromMinutes(5);

        private readonly object _lock;

        private readonly string _source;

        private readonly string _channel;

        private readonly Func<bool> _wanted;

        private readonly TimeSpan _linger;

        private SocialStream _stream;

        private bool _connected;

        private bool _wasConnected;

        private bool _suspended;

        private bool _following;

        private bool _waiting;

        private bool _watchingNetwork;

        private string _accountId;

        private int _generation;

        private int _lingerGeneration;

        private TimeSpan _reconnectDelay = MinimumReconnectDelay;

        public SocialStreamKeeper(object syncRoot, string source, string channel, Func<bool> wanted, TimeSpan linger)
        {
            _lock = syncRoot;
            _source = source;
            _channel = channel;
            _wanted = wanted;
            _linger = linger;
        }

        public Func<bool> MayConnect { get; set; }

        public Action<SocialStream> Attach { get; set; }

        public Action<SocialStream> Detach { get; set; }

        public Func<SocialStream, bool, Action> Connected { get; set; }

        public Action Dropped { get; set; }

        public SocialStream Live
        {
            get
            {
                lock (_lock)
                {
                    return _connected ? _stream : null;
                }
            }
        }

        public bool NeedsStart
        {
            get
            {
                lock (_lock)
                {
                    return _stream == null && !_suspended && _wanted();
                }
            }
        }

        public void FollowAccount()
        {
            lock (_lock)
            {
                if (_following) return;
                _following = true;
                _accountId = SocialContentService.CurrentAccountId();
            }

            ProfileService.AuthStateChanged += OnAuthStateChanged;
        }

        public void Suspend()
        {
            lock (_lock)
            {
                _suspended = true;
            }

            Stop();
        }

        public void Resume()
        {
            bool wanted;
            lock (_lock)
            {
                _suspended = false;
                wanted = _wanted();
            }

            if (wanted) Start();
        }

        public int OnDemandChanged()
        {
            lock (_lock)
            {
                if (_wanted())
                {
                    _lingerGeneration++;
                    return 0;
                }

                return _stream != null ? ++_lingerGeneration : 0;
            }
        }

        public void CloseWhenIdle(int ticket)
        {
            if (ticket != 0) CloseAfterLinger(ticket);
        }

        public void Start()
        {
            int generation;
            lock (_lock)
            {
                if (_stream != null || _suspended || !_wanted()) return;
                _waiting = false;
                generation = ++_generation;
            }

            Connect(generation);
        }

        public void Stop()
        {
            SocialStream stream;
            lock (_lock)
            {
                stream = _stream;
                _stream = null;
                _connected = false;
                _waiting = false;
                _generation++;
                _reconnectDelay = MinimumReconnectDelay;
                Dropped?.Invoke();
            }

            if (stream == null) return;

            Unhook(stream);
            stream.Dispose();
        }

        private async void Connect(int generation)
        {
            try
            {
                var mayConnect = MayConnect;
                if (mayConnect != null && !mayConnect()) return;

                var token = await MisskeyAuthService.TryGetTokenAsync();
                if (string.IsNullOrEmpty(token)) return;

                var stream = new SocialStream(_channel);
                lock (_lock)
                {
                    if (generation != _generation || _stream != null || _suspended || !_wanted()) return;
                    _stream = stream;
                }

                Hook(stream);

                if (!await stream.ConnectAsync(token, CancellationToken.None)) return;

                Action afterConnect;
                lock (_lock)
                {
                    if (!ReferenceEquals(_stream, stream)) return;

                    var reconnected = _wasConnected;
                    _wasConnected = true;
                    _connected = true;
                    _reconnectDelay = MinimumReconnectDelay;
                    var connected = Connected;
                    afterConnect = connected == null ? null : connected(stream, reconnected);
                }

                afterConnect?.Invoke();
            }
            catch (Exception ex)
            {
                AppLog.Error($"{_source}: connect failed", ex);
            }
        }

        private void Hook(SocialStream stream)
        {
            Attach?.Invoke(stream);
            stream.Closed += OnStreamClosed;
        }

        private void Unhook(SocialStream stream)
        {
            Detach?.Invoke(stream);
            stream.Closed -= OnStreamClosed;
        }

        private void OnStreamClosed(object sender, EventArgs e)
        {
            var stream = sender as SocialStream;
            if (stream == null) return;

            Unhook(stream);

            int generation;
            TimeSpan delay;
            lock (_lock)
            {
                if (!ReferenceEquals(_stream, stream)) return;

                _stream = null;
                _connected = false;
                Dropped?.Invoke();
                generation = _generation;

                delay = _reconnectDelay;
                var doubled = TimeSpan.FromTicks(_reconnectDelay.Ticks * 2);
                _reconnectDelay = doubled > MaximumReconnectDelay ? MaximumReconnectDelay : doubled;
            }

            if (stream.Unauthorized)
            {
                AppLog.Warning($"{_source}: the stream refused the token; not reconnecting");
                return;
            }

            lock (_lock)
            {
                if (generation != _generation || _stream != null) return;
                _waiting = true;
            }

            WatchNetwork();
            ReconnectAfter(delay, generation);
        }

        private void WatchNetwork()
        {
            lock (_lock)
            {
                if (_watchingNetwork) return;
                _watchingNetwork = true;
            }

            try
            {
                NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged;
            }
            catch (Exception ex)
            {
                AppLog.Error($"{_source}: could not watch the connection", ex);
            }
        }

        private void OnNetworkStatusChanged(object sender)
        {
            try
            {
                lock (_lock)
                {
                    if (!_waiting) return;
                }

                var connection = NetworkInformation.GetInternetConnectionProfile();
                if (connection == null || connection.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.InternetAccess) return;

                lock (_lock)
                {
                    if (!_waiting) return;
                    _reconnectDelay = MinimumReconnectDelay;
                }

                Start();
            }
            catch (Exception ex)
            {
                AppLog.Error($"{_source}: could not reconnect when the connection came back", ex);
            }
        }

        private async void ReconnectAfter(TimeSpan delay, int generation)
        {
            try
            {
                await Task.Delay(delay);

                lock (_lock)
                {
                    if (generation != _generation || _stream != null) return;
                }

                Start();
            }
            catch (Exception ex)
            {
                AppLog.Error($"{_source}: reconnect failed", ex);
            }
        }

        private async void CloseAfterLinger(int generation)
        {
            try
            {
                await Task.Delay(_linger);

                lock (_lock)
                {
                    if (generation != _lingerGeneration || _wanted()) return;
                    _wasConnected = false;
                }

                Stop();
            }
            catch (Exception ex)
            {
                AppLog.Error($"{_source}: could not close the idle stream", ex);
            }
        }

        private void OnAuthStateChanged(object sender, bool isSignedIn)
        {
            try
            {
                var account = SocialContentService.CurrentAccountId();
                bool wanted;
                lock (_lock)
                {
                    if (string.Equals(account, _accountId, StringComparison.Ordinal)) return;

                    _accountId = account;
                    _wasConnected = false;
                    wanted = _wanted();
                }

                Stop();
                if (wanted && account != null) Start();
            }
            catch (Exception ex)
            {
                AppLog.Error($"{_source}: account change handling failed", ex);
            }
        }
    }
}
