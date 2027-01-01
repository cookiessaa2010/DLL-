using System;
using System.Collections.Generic;

namespace KaiCleave
{
    internal enum HitDecision { Accept, Duplicate, Limit }
    internal enum SwingBoundary { Same, First, Release, Weapon, Direction, Progress, Timeout, ClockReset }

    // One instance per attacker, accessed under SwingTracker's lock. Time is simulation time.
    internal sealed class SwingWindow
    {
        private readonly HashSet<int> _victims = new HashSet<int>();
        private bool _initialized, _nextRelease;
        private int _readyChannels, _slot, _direction;
        private float _peak;
        private double _last;
        internal int Id { get; private set; }
        internal int Count => _victims.Count;

        // A release alone may be sampled repeatedly. Only a ready stage observed
        // after the last contact, followed by release on that channel, arms a new swing.
        internal void Observe(int readyChannels, int releaseChannels)
        {
            if (!_initialized) return;
            if ((_readyChannels & releaseChannels) != 0) _nextRelease = true;
            _readyChannels = readyChannels;
        }

        internal SwingBoundary Contact(int slot, int direction, float progress, double seconds)
        {
            SwingBoundary reason =
                !_initialized ? SwingBoundary.First :
                _nextRelease ? SwingBoundary.Release :
                slot != _slot ? SwingBoundary.Weapon :
                seconds < _last ? SwingBoundary.ClockReset :
                seconds - _last > 0.900 ? SwingBoundary.Timeout :
                progress + 0.05f < _peak ? SwingBoundary.Progress :
                direction != _direction && progress < 0.35f ? SwingBoundary.Direction :
                SwingBoundary.Same;

            if (reason != SwingBoundary.Same)
            {
                _victims.Clear();
                _slot = slot;
                _direction = direction;
                _peak = progress;
                _initialized = true;
                Id++;
            }
            _readyChannels = 0;
            _nextRelease = false;
            _peak = Math.Max(progress, _peak);
            _last = seconds;
            return reason;
        }

        internal HitDecision Register(int victim, int cap)
        {
            if (_victims.Contains(victim)) return HitDecision.Duplicate;
            if (Count >= cap) return HitDecision.Limit;
            _victims.Add(victim);
            return HitDecision.Accept;
        }

        internal void Cancel(int id, int victim)
        {
            if (Id == id) _victims.Remove(victim);
        }
    }
}
