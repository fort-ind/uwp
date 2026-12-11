using System;
using System.Collections.Generic;

namespace Fort.ind_UWP
{
    internal sealed class EventHookups
    {
        private readonly List<Hookup> _hookups = new List<Hookup>();

        public bool IsAttached
        {
            get { return _hookups.Count > 0 && _hookups.TrueForAll(hookup => hookup.IsAttached); }
        }

        public EventHookups Add(Action attach, Action detach, Action whenAttached = null)
        {
            _hookups.Add(new Hookup(attach, detach, whenAttached));
            return this;
        }

        public void Attach()
        {
            foreach (var hookup in _hookups)
            {
                hookup.Attach();
            }
        }

        public void Detach()
        {
            foreach (var hookup in _hookups)
            {
                hookup.Detach();
            }
        }

        private sealed class Hookup
        {
            private readonly Action _attach;

            private readonly Action _detach;

            private readonly Action _whenAttached;

            public Hookup(Action attach, Action detach, Action whenAttached)
            {
                _attach = attach;
                _detach = detach;
                _whenAttached = whenAttached;
            }

            public bool IsAttached { get; private set; }

            public void Attach()
            {
                if (IsAttached) return;

                _attach();
                IsAttached = true;
                _whenAttached?.Invoke();
            }

            public void Detach()
            {
                if (!IsAttached) return;

                _detach();
                IsAttached = false;
            }
        }
    }
}
