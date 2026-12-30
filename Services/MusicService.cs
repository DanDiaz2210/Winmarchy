using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Windows.Foundation;
using Windows.Media.Control;

namespace Winmarchy.Services
{
    public class MusicState
    {
        public bool HasMedia { get; set; }
        public bool IsPlaying { get; set; }
        public string TrackTitle { get; set; }
        public string TrackArtist { get; set; }
        public string PlayerIdentity { get; set; }
        public double PositionSeconds { get; set; }
        public double LengthSeconds { get; set; }
        public DateTime PositionTimestampUtc { get; set; }
        public bool CanGoPrevious { get; set; }
        public bool CanGoNext { get; set; }
        public bool CanPlay { get; set; }
        public bool CanPause { get; set; }
        public bool CanTogglePlayPause { get; set; }
        public bool CanSeek { get; set; }

        public MusicState()
        {
            TrackTitle = string.Empty;
            TrackArtist = string.Empty;
            PlayerIdentity = string.Empty;
            PositionTimestampUtc = DateTime.UtcNow;
            CanGoPrevious = true;
            CanGoNext = true;
            CanPlay = true;
            CanPause = true;
            CanTogglePlayPause = true;
        }

        public string DisplayLabel
        {
            get
            {
                if (!string.IsNullOrEmpty(TrackTitle) && !string.IsNullOrEmpty(TrackArtist))
                    return TrackTitle + " — " + TrackArtist;
                if (!string.IsNullOrEmpty(TrackTitle))
                    return TrackTitle;
                if (!string.IsNullOrEmpty(TrackArtist))
                    return TrackArtist;
                if (!string.IsNullOrEmpty(PlayerIdentity))
                    return PlayerIdentity;
                return string.Empty;
            }
        }

        public string TooltipText
        {
            get
            {
                if (!HasMedia) return string.Empty;
                string label = !string.IsNullOrEmpty(DisplayLabel) ? DisplayLabel : "Música";
                return (IsPlaying ? label : (label + " (En pausa)")) + "\nClic en el título para abrir reproductor";
            }
        }

        public double GetLivePositionSeconds()
        {
            double pos = PositionSeconds;
            if (IsPlaying && PositionTimestampUtc != DateTime.MinValue)
            {
                double elapsed = (DateTime.UtcNow - PositionTimestampUtc).TotalSeconds;
                if (elapsed > 0 && elapsed < 3600)
                {
                    pos += elapsed;
                }
            }
            if (pos < 0) pos = 0;
            if (LengthSeconds > 0 && pos > LengthSeconds) pos = LengthSeconds;
            return pos;
        }

        public static string FormatDuration(double sec)
        {
            int total = Math.Max(0, (int)Math.Floor(sec));
            int hrs = total / 3600;
            int mins = (total % 3600) / 60;
            int secs = total % 60;
            if (hrs > 0)
                return string.Format("{0}:{1:D2}:{2:D2}", hrs, mins, secs);
            return string.Format("{0}:{1:D2}", mins, secs);
        }

        public MusicState Clone()
        {
            return new MusicState
            {
                HasMedia = HasMedia,
                IsPlaying = IsPlaying,
                TrackTitle = TrackTitle,
                TrackArtist = TrackArtist,
                PlayerIdentity = PlayerIdentity,
                PositionSeconds = PositionSeconds,
                LengthSeconds = LengthSeconds,
                PositionTimestampUtc = PositionTimestampUtc,
                CanGoPrevious = CanGoPrevious,
                CanGoNext = CanGoNext,
                CanPlay = CanPlay,
                CanPause = CanPause,
                CanTogglePlayPause = CanTogglePlayPause,
                CanSeek = CanSeek
            };
        }
    }

    /// <summary>
    /// Universal Windows 11 media controller & metadata tracker powered by native WinRT SMTC
    /// (GlobalSystemMediaTransportControlsSessionManager) + AudioSpectrumService (WASAPI Loopback).
    /// Works with Zen Browser, Firefox, Chrome, Edge, Brave, Spotify, VLC, Apple Music, Tidal, etc.
    /// </summary>
    public class MusicService : IDisposable
    {
        private sealed class SessionEntry
        {
            public GlobalSystemMediaTransportControlsSession Session;
            public DateTime LastActivityUtc;
            public GlobalSystemMediaTransportControlsSessionPlaybackStatus LastStatus;
        }

        private readonly object _sync = new object();
        private readonly AudioSpectrumService _spectrum;
        private readonly Timer _pollTimer;
        private readonly List<SessionEntry> _sessionEntries = new List<SessionEntry>();

        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private GlobalSystemMediaTransportControlsSession _trackedSession;
        private MusicState _state = new MusicState();
        private bool _enabled;
        private bool _disposed;
        private int _refreshing;
        private long _timelineStartTicks;

        public event Action<MusicState> StateChanged;
        public event Action<double[]> SpectrumUpdated;

        public bool IsEnabled
        {
            get { return _enabled; }
        }

        public MusicService()
        {
            _spectrum = new AudioSpectrumService();
            _spectrum.LevelsUpdated += OnSpectrumLevelsUpdated;
            _pollTimer = new Timer(OnPollTimer, null, Timeout.Infinite, Timeout.Infinite);
        }

        public MusicState GetState()
        {
            lock (_sync)
            {
                return _state.Clone();
            }
        }

        public double[] GetLevels20()
        {
            return _spectrum.GetLevels20();
        }

        public void SetEnabled(bool enabled)
        {
            if (_disposed) return;

            bool changed;
            lock (_sync)
            {
                changed = (_enabled != enabled);
                _enabled = enabled;
            }

            if (!enabled)
            {
                _pollTimer.Change(Timeout.Infinite, Timeout.Infinite);
                _spectrum.SetActive(false);
                DetachManagerAndSession();
                PublishState(new MusicState());
                return;
            }

            if (changed || _manager == null)
            {
                _pollTimer.Change(1200, 1400);
                TriggerRefreshAsync();
            }
        }

        public void RefreshNowAsync()
        {
            if (!_enabled || _disposed) return;
            TriggerRefreshAsync();
        }

        public void TriggerPrevious()
        {
            if (!_enabled || _disposed) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool handled = false;
                try
                {
                    var session = GetCurrentTrackedOrBestSession();
                    if (session != null)
                    {
                        handled = WaitWinRtOp(session.TrySkipPreviousAsync(), 1200);
                    }
                }
                catch { }

                if (!handled) NativeMethods.SendMediaPrevious();
                Thread.Sleep(180);
                RefreshInternal();
            });
        }

        public void TriggerPlayPause()
        {
            if (!_enabled || _disposed) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool handled = false;
                try
                {
                    var session = GetCurrentTrackedOrBestSession();
                    if (session != null)
                    {
                        var info = session.GetPlaybackInfo();
                        bool isPlaying = info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                        if (info != null && info.Controls != null && info.Controls.IsPlayPauseToggleEnabled)
                        {
                            handled = WaitWinRtOp(session.TryTogglePlayPauseAsync(), 1200);
                        }
                        if (!handled)
                        {
                            if (isPlaying)
                                handled = WaitWinRtOp(session.TryPauseAsync(), 1200);
                            else
                                handled = WaitWinRtOp(session.TryPlayAsync(), 1200);
                        }
                    }
                }
                catch { }

                if (!handled) NativeMethods.SendMediaPlayPause();
                Thread.Sleep(180);
                RefreshInternal();
            });
        }

        public void TriggerNext()
        {
            if (!_enabled || _disposed) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool handled = false;
                try
                {
                    var session = GetCurrentTrackedOrBestSession();
                    if (session != null)
                    {
                        handled = WaitWinRtOp(session.TrySkipNextAsync(), 1200);
                    }
                }
                catch { }

                if (!handled) NativeMethods.SendMediaNext();
                Thread.Sleep(180);
                RefreshInternal();
            });
        }

        public void SeekBy(double deltaSeconds)
        {
            if (!_enabled || _disposed) return;
            var snapshot = GetState();
            double target = snapshot.GetLivePositionSeconds() + deltaSeconds;
            if (target < 0) target = 0;
            if (snapshot.LengthSeconds > 0 && target > snapshot.LengthSeconds)
                target = snapshot.LengthSeconds;
            SeekTo(target);
        }

        public void SeekTo(double targetSeconds)
        {
            if (!_enabled || _disposed) return;

            double clamped = Math.Max(0, targetSeconds);
            long startTicks;
            lock (_sync)
            {
                if (_state.LengthSeconds > 0 && clamped > _state.LengthSeconds)
                    clamped = _state.LengthSeconds;
                _state.PositionSeconds = clamped;
                _state.PositionTimestampUtc = DateTime.UtcNow;
                startTicks = _timelineStartTicks;
            }
            RaiseStateChanged(GetState());

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var session = GetCurrentTrackedOrBestSession();
                    if (session != null)
                    {
                        long targetTicks = startTicks + TimeSpan.FromSeconds(clamped).Ticks;
                        if (targetTicks < 0) targetTicks = 0;
                        WaitWinRtOp(session.TryChangePlaybackPositionAsync(targetTicks), 1200);
                    }
                }
                catch { }

                Thread.Sleep(220);
                RefreshInternal();
            });
        }

        public void Dispose()
        {
            _disposed = true;
            _enabled = false;
            try { _pollTimer.Dispose(); } catch { }
            try { _spectrum.Dispose(); } catch { }
            DetachManagerAndSession();
        }

        private void OnSpectrumLevelsUpdated(double[] levels)
        {
            var handler = SpectrumUpdated;
            if (handler != null)
            {
                try { handler(levels); } catch { }
            }
        }

        private void OnPollTimer(object state)
        {
            if (!_enabled || _disposed) return;
            TriggerRefreshAsync();
        }

        private void TriggerRefreshAsync()
        {
            if (Interlocked.CompareExchange(ref _refreshing, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    RefreshInternal();
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshing, 0);
                }
            });
        }

        private bool EnsureManager()
        {
            if (_manager != null) return true;
            try
            {
                var mgr = WaitWinRtOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync(), 2500);
                if (mgr == null) return false;
                lock (_sync)
                {
                    if (_disposed || !_enabled) return false;
                    if (_manager == null)
                    {
                        _manager = mgr;
                        _manager.SessionsChanged += OnSessionsChanged;
                        _manager.CurrentSessionChanged += OnCurrentSessionChanged;
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
        {
            TriggerRefreshAsync();
        }

        private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        {
            TriggerRefreshAsync();
        }

        private void OnSessionMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
        {
            RecordSessionActivity(sender, false);
            TriggerRefreshAsync();
        }

        private void OnSessionPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
        {
            RecordSessionActivity(sender, true);
            TriggerRefreshAsync();
        }

        private void OnSessionTimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
        {
            RecordSessionActivity(sender, false);
            TriggerRefreshAsync();
        }

        private void RecordSessionActivity(GlobalSystemMediaTransportControlsSession session, bool fromPlaybackInfo)
        {
            if (session == null) return;
            GlobalSystemMediaTransportControlsSessionPlaybackStatus status = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
            try
            {
                var pb = session.GetPlaybackInfo();
                if (pb != null) status = pb.PlaybackStatus;
            }
            catch { }

            lock (_sync)
            {
                for (int i = 0; i < _sessionEntries.Count; i++)
                {
                    var entry = _sessionEntries[i];
                    if (SessionEquals(entry.Session, session))
                    {
                        bool becamePlaying = status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing &&
                                             entry.LastStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                        if (becamePlaying || status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing || !fromPlaybackInfo)
                        {
                            entry.LastActivityUtc = DateTime.UtcNow;
                        }
                        entry.LastStatus = status;
                        break;
                    }
                }
            }
        }

        private static bool SessionEquals(GlobalSystemMediaTransportControlsSession a, GlobalSystemMediaTransportControlsSession b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            try { return a.Equals(b); } catch { return false; }
        }

        private void SyncSessionSubscriptions(IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions, GlobalSystemMediaTransportControlsSession current)
        {
            var active = new List<GlobalSystemMediaTransportControlsSession>();
            if (sessions != null)
            {
                for (int i = 0; i < sessions.Count; i++)
                {
                    var s = sessions[i];
                    if (s != null && !ContainsSession(active, s))
                        active.Add(s);
                }
            }
            if (current != null && !ContainsSession(active, current))
            {
                active.Add(current);
            }

            lock (_sync)
            {
                for (int i = _sessionEntries.Count - 1; i >= 0; i--)
                {
                    var entry = _sessionEntries[i];
                    if (!ContainsSession(active, entry.Session))
                    {
                        UnsubscribeSession(entry.Session);
                        _sessionEntries.RemoveAt(i);
                    }
                }

                for (int i = 0; i < active.Count; i++)
                {
                    var s = active[i];
                    bool exists = false;
                    for (int j = 0; j < _sessionEntries.Count; j++)
                    {
                        if (SessionEquals(_sessionEntries[j].Session, s))
                        {
                            exists = true;
                            break;
                        }
                    }

                    if (!exists)
                    {
                        GlobalSystemMediaTransportControlsSessionPlaybackStatus status = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
                        try
                        {
                            var pb = s.GetPlaybackInfo();
                            if (pb != null) status = pb.PlaybackStatus;
                        }
                        catch { }

                        var entry = new SessionEntry
                        {
                            Session = s,
                            LastStatus = status,
                            LastActivityUtc = (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                                ? DateTime.UtcNow
                                : DateTime.MinValue
                        };
                        SubscribeSession(s);
                        _sessionEntries.Add(entry);
                    }
                }
            }
        }

        private static bool ContainsSession(List<GlobalSystemMediaTransportControlsSession> list, GlobalSystemMediaTransportControlsSession target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (SessionEquals(list[i], target)) return true;
            }
            return false;
        }

        private void SubscribeSession(GlobalSystemMediaTransportControlsSession session)
        {
            if (session == null) return;
            try
            {
                session.MediaPropertiesChanged += OnSessionMediaPropertiesChanged;
                session.PlaybackInfoChanged += OnSessionPlaybackInfoChanged;
                session.TimelinePropertiesChanged += OnSessionTimelinePropertiesChanged;
            }
            catch { }
        }

        private void UnsubscribeSession(GlobalSystemMediaTransportControlsSession session)
        {
            if (session == null) return;
            try
            {
                session.MediaPropertiesChanged -= OnSessionMediaPropertiesChanged;
                session.PlaybackInfoChanged -= OnSessionPlaybackInfoChanged;
                session.TimelinePropertiesChanged -= OnSessionTimelinePropertiesChanged;
            }
            catch { }
        }

        private DateTime GetSessionActivityUtc(GlobalSystemMediaTransportControlsSession session)
        {
            lock (_sync)
            {
                for (int i = 0; i < _sessionEntries.Count; i++)
                {
                    if (SessionEquals(_sessionEntries[i].Session, session))
                        return _sessionEntries[i].LastActivityUtc;
                }
            }
            return DateTime.MinValue;
        }

        private void TrackSession(GlobalSystemMediaTransportControlsSession session)
        {
            lock (_sync)
            {
                _trackedSession = session;
            }
        }

        private void DetachManagerAndSession()
        {
            lock (_sync)
            {
                _trackedSession = null;
                for (int i = 0; i < _sessionEntries.Count; i++)
                {
                    UnsubscribeSession(_sessionEntries[i].Session);
                }
                _sessionEntries.Clear();

                if (_manager != null)
                {
                    try
                    {
                        _manager.SessionsChanged -= OnSessionsChanged;
                        _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
                    }
                    catch { }
                    _manager = null;
                }
            }
        }

        private GlobalSystemMediaTransportControlsSession GetCurrentTrackedOrBestSession()
        {
            lock (_sync)
            {
                if (_trackedSession != null) return _trackedSession;
            }
            if (!EnsureManager()) return null;
            return SelectBestSession(_manager);
        }

        private void RefreshInternal()
        {
            if (!_enabled || _disposed) return;

            if (!EnsureManager())
            {
                _spectrum.SetActive(false);
                PublishState(new MusicState());
                return;
            }

            try
            {
                var session = SelectBestSession(_manager);
                TrackSession(session);

                if (session == null)
                {
                    _spectrum.SetActive(false);
                    PublishState(new MusicState());
                    return;
                }

                var next = BuildStateFromSession(session);
                _spectrum.SetActive(_enabled && next.HasMedia && next.IsPlaying);
                PublishState(next);
            }
            catch
            {
                _spectrum.SetActive(false);
            }
        }

        private GlobalSystemMediaTransportControlsSession SelectBestSession(GlobalSystemMediaTransportControlsSessionManager mgr)
        {
            if (mgr == null) return null;

            IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions = null;
            try { sessions = mgr.GetSessions(); } catch { }

            GlobalSystemMediaTransportControlsSession current = null;
            try { current = mgr.GetCurrentSession(); } catch { }

            SyncSessionSubscriptions(sessions, current);

            var candidates = new List<GlobalSystemMediaTransportControlsSession>();
            if (sessions != null)
            {
                for (int i = 0; i < sessions.Count; i++)
                {
                    var s = sessions[i];
                    if (s != null && !ContainsSession(candidates, s))
                        candidates.Add(s);
                }
            }
            if (current != null && !ContainsSession(candidates, current))
            {
                candidates.Add(current);
            }

            GlobalSystemMediaTransportControlsSession bestSession = null;
            int bestTier = -1;
            DateTime bestTimeUtc = DateTime.MinValue;
            bool bestIsCurrent = false;

            DateTime nowUtc = DateTime.UtcNow;

            for (int i = 0; i < candidates.Count; i++)
            {
                var s = candidates[i];
                GlobalSystemMediaTransportControlsSessionPlaybackInfo pb = null;
                try { pb = s.GetPlaybackInfo(); } catch { }
                if (pb == null) continue;

                var status = pb.PlaybackStatus;
                if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed ||
                    status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped)
                {
                    continue;
                }

                int tier;
                if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    tier = 3;
                }
                else if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing ||
                         status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Opened)
                {
                    tier = 2;
                }
                else if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)
                {
                    tier = 1;
                }
                else
                {
                    tier = 0;
                }

                DateTime activityUtc = GetSessionActivityUtc(s);
                DateTime timelineUtc = DateTime.MinValue;
                try
                {
                    var tl = s.GetTimelineProperties();
                    if (tl != null)
                    {
                        DateTime tlUpdated = tl.LastUpdatedTime.UtcDateTime;
                        if (tlUpdated.Year > 2000 && tlUpdated <= nowUtc.AddSeconds(5))
                        {
                            timelineUtc = tlUpdated;
                        }

                        // If a Playing session already reached the end of a finite track (common in voice notes),
                        // demote it below actively playing sessions so it doesn't shadow newly started music.
                        if (tier == 3 && tl.EndTime > tl.StartTime && tl.Position >= tl.EndTime)
                        {
                            tier = 2;
                        }
                    }
                }
                catch { }

                DateTime effectiveTimeUtc = activityUtc > timelineUtc ? activityUtc : timelineUtc;
                bool isCurrent = SessionEquals(s, current);

                bool isBetter = false;
                if (bestSession == null || tier > bestTier)
                {
                    isBetter = true;
                }
                else if (tier == bestTier)
                {
                    if (effectiveTimeUtc > bestTimeUtc)
                        isBetter = true;
                    else if (effectiveTimeUtc == bestTimeUtc && isCurrent && !bestIsCurrent)
                        isBetter = true;
                }

                if (isBetter)
                {
                    bestSession = s;
                    bestTier = tier;
                    bestTimeUtc = effectiveTimeUtc;
                    bestIsCurrent = isCurrent;
                }
            }

            return bestSession ?? current;
        }

        private MusicState BuildStateFromSession(GlobalSystemMediaTransportControlsSession session)
        {
            var next = new MusicState();

            try
            {
                var pb = session.GetPlaybackInfo();
                if (pb != null)
                {
                    var status = pb.PlaybackStatus;
                    next.IsPlaying = (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);

                    if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed ||
                        status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped)
                    {
                        // Still inspect metadata; some players report Stopped when idle
                        if (!next.IsPlaying)
                        {
                            return new MusicState();
                        }
                    }

                    if (pb.Controls != null)
                    {
                        next.CanGoPrevious = pb.Controls.IsPreviousEnabled;
                        next.CanGoNext = pb.Controls.IsNextEnabled;
                        next.CanPlay = pb.Controls.IsPlayEnabled;
                        next.CanPause = pb.Controls.IsPauseEnabled;
                        next.CanTogglePlayPause = pb.Controls.IsPlayPauseToggleEnabled;
                        next.CanSeek = pb.Controls.IsPlaybackPositionEnabled;
                    }
                }
            }
            catch { }

            try
            {
                var media = WaitWinRtOp(session.TryGetMediaPropertiesAsync(), 1200);
                if (media != null)
                {
                    next.TrackTitle = (media.Title ?? string.Empty).Trim();
                    next.TrackArtist = (media.Artist ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(next.TrackArtist) && !string.IsNullOrEmpty(media.AlbumArtist))
                    {
                        next.TrackArtist = media.AlbumArtist.Trim();
                    }
                }
            }
            catch { }

            try
            {
                next.PlayerIdentity = FormatAppIdentity(session.SourceAppUserModelId);
            }
            catch { }

            try
            {
                var tl = session.GetTimelineProperties();
                if (tl != null)
                {
                    TimeSpan start = tl.StartTime;
                    TimeSpan end = tl.EndTime;
                    TimeSpan pos = tl.Position;

                    lock (_sync)
                    {
                        _timelineStartTicks = start.Ticks;
                    }

                    double lengthSec = (end - start).TotalSeconds;
                    double posSec = (pos - start).TotalSeconds;
                    if (lengthSec > 0 && lengthSec < 86400 * 7)
                    {
                        next.LengthSeconds = lengthSec;
                        next.PositionSeconds = Math.Max(0, Math.Min(lengthSec, posSec));
                    }
                    else
                    {
                        next.LengthSeconds = 0;
                        next.PositionSeconds = Math.Max(0, posSec);
                    }

                    DateTime updatedUtc = tl.LastUpdatedTime.UtcDateTime;
                    if (updatedUtc.Year > 2000 && updatedUtc <= DateTime.UtcNow.AddSeconds(2))
                        next.PositionTimestampUtc = updatedUtc;
                    else
                        next.PositionTimestampUtc = DateTime.UtcNow;
                }
            }
            catch { }

            next.HasMedia = next.IsPlaying ||
                            !string.IsNullOrEmpty(next.TrackTitle) ||
                            !string.IsNullOrEmpty(next.TrackArtist);

            return next;
        }

        private void PublishState(MusicState next)
        {
            bool changed;
            lock (_sync)
            {
                changed =
                    _state.HasMedia != next.HasMedia ||
                    _state.IsPlaying != next.IsPlaying ||
                    !string.Equals(_state.TrackTitle, next.TrackTitle, StringComparison.Ordinal) ||
                    !string.Equals(_state.TrackArtist, next.TrackArtist, StringComparison.Ordinal) ||
                    !string.Equals(_state.PlayerIdentity, next.PlayerIdentity, StringComparison.Ordinal) ||
                    Math.Abs(_state.LengthSeconds - next.LengthSeconds) >= 0.5 ||
                    Math.Abs(_state.PositionSeconds - next.PositionSeconds) >= 0.75 ||
                    _state.CanGoPrevious != next.CanGoPrevious ||
                    _state.CanGoNext != next.CanGoNext ||
                    _state.CanSeek != next.CanSeek;

                _state = next;
            }

            if (changed)
            {
                RaiseStateChanged(next.Clone());
            }
        }

        private void RaiseStateChanged(MusicState snapshot)
        {
            var handler = StateChanged;
            if (handler != null)
            {
                try { handler(snapshot); } catch { }
            }
        }

        private static T WaitWinRtOp<T>(IAsyncOperation<T> op, int timeoutMs)
        {
            if (op == null) return default(T);
            if (op.Status == AsyncStatus.Completed) return op.GetResults();
            if (op.Status == AsyncStatus.Error || op.Status == AsyncStatus.Canceled) return default(T);

            using (var ev = new ManualResetEventSlim(false))
            {
                op.Completed = (info, status) =>
                {
                    try { ev.Set(); } catch { }
                };

                if (op.Status == AsyncStatus.Completed) return op.GetResults();
                if (!ev.Wait(timeoutMs)) return default(T);
                return op.Status == AsyncStatus.Completed ? op.GetResults() : default(T);
            }
        }

        private static string FormatAppIdentity(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return string.Empty;
            string low = aumid.ToLowerInvariant();

            if (low.Contains("spotify")) return "Spotify";
            if (low.Contains("zen")) return "Zen Browser";
            if (low.Contains("firefox")) return "Firefox";
            if (low.Contains("msedge")) return "Edge";
            if (low.Contains("chrome")) return "Chrome";
            if (low.Contains("brave")) return "Brave";
            if (low.Contains("opera")) return "Opera";
            if (low.Contains("vivaldi")) return "Vivaldi";
            if (low.Contains("vlc")) return "VLC";
            if (low.Contains("applemusic")) return "Apple Music";
            if (low.Contains("tidal")) return "TIDAL";
            if (low.Contains("deezer")) return "Deezer";
            if (low.Contains("foobar2000")) return "foobar2000";
            if (low.Contains("mpv")) return "mpv";
            if (low.Contains("zune") || low.Contains("mediaplayer")) return "Media Player";

            int bang = aumid.IndexOf('!');
            string clean = bang > 0 ? aumid.Substring(0, bang) : aumid;
            int underscore = clean.IndexOf('_');
            if (underscore > 0) clean = clean.Substring(0, underscore);

            try
            {
                clean = Path.GetFileNameWithoutExtension(clean);
            }
            catch { }

            if (string.IsNullOrEmpty(clean)) return string.Empty;
            if (clean.Length > 1)
                return char.ToUpperInvariant(clean[0]) + clean.Substring(1);
            return clean;
        }
    }
}
