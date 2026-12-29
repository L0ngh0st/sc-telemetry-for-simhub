// A recorded flight, played back: the bridge's Record button makes the file, and its frames go to the plugin's own UDP
// port again, each at its own time. For the HUD, the lights and the shakers nothing differs from the live flight.
//   Recording     reads the file, one frame at a time, so a long flight never fills SimHub's memory. In place of a file, it can read the demo
//   ReplaySender  the clock: which frame is due, and when to stop
// A recording can come from somebody else (testers share them), so nothing in the file is trusted: whatever it holds,
// SimHub must go on running.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// A recording, read from its start to its end. Each line is {"t": seconds, "frame": {what the bridge sent}}
    /// (bridge/recording.py). A line that is not one is left out.
    sealed class Recording : IDisposable
    {
        /// One packet cannot hold more, so a longer line is no frame.
        const int LongestLine = 65000;
        /// In place of a file's path: the demo's sample flight. No file can have this name.
        public const string Sample = "<sample>";
        /// A pause longer than this, in seconds, is played as this: the HUD has the time to say NO SIGNAL, nobody waits for minutes.
        public const double LongestPause = 3.0;

        readonly TextReader text;
        /// The time written on the last frame read, and that frame's place in the replay, both in seconds.
        double written, at;
        bool first = true;
        volatile bool cancelled;

        /// Opens the file, compressed as the bridge writes it, or already unpacked. Throws when it cannot be opened.
        public Recording(string path)
        {
            if (path == Sample) { text = new LinesReader(DemoStages.Lines()); return; }
            Stream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                bool packed = file.ReadByte() == 0x1F && file.ReadByte() == 0x8B;   // how every gzip file begins
                file.Position = 0;
                text = new StreamReader(packed ? new GZipStream(file, CompressionMode.Decompress) : file, Encoding.UTF8);
            }
            catch
            {
                file.Dispose();
                throw;
            }
        }

        public void Dispose() { text.Dispose(); }

        /// Ends the reading at once, from any thread.
        public void Cancel() { cancelled = true; }

        /// The next frame, as the bridge sent it, and when it is due, in seconds from the first one. False at the end.
        public bool Next(out double due, out string frame)
        {
            string line;
            while ((line = Line()) != null)
            {
                double t;
                if (!Read(line, out t, out frame)) continue;
                // The first frame plays at once. A time that goes back plays right after the frame before it.
                if (!first) at += Math.Min(LongestPause, Math.Max(0.0, t - written));
                first = false;
                written = t;
                due = at;
                return true;
            }
            due = at;
            frame = null;
            return false;
        }

        /// The next line, or null at the end. A line that is too long comes back empty and is never kept in memory.
        string Line()
        {
            var line = new StringBuilder();
            bool any = false, tooLong = false;
            try
            {
                int c;
                while (!cancelled && (c = text.Read()) >= 0)
                {
                    any = true;
                    if (c == '\n') return tooLong ? "" : line.ToString();
                    if (line.Length >= LongestLine) { tooLong = true; line.Clear(); }
                    if (!tooLong) line.Append((char)c);
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException)
            {
                // The file is cut short, as when the computer stopped while it was recorded: what came before still plays.
                return null;
            }
            return any && !cancelled && !tooLong ? line.ToString() : null;
        }

        /// Takes a line apart without reading the frame itself: Frame.Read does that when it arrives.
        static bool Read(string line, out double t, out string frame)
        {
            t = 0.0;
            frame = null;
            try
            {
                using (var json = new JsonTextReader(new StringReader(line)) { DateParseHandling = DateParseHandling.None })
                {
                    if (!json.Read() || json.TokenType != JsonToken.StartObject) return false;
                    if (!json.Read() || !"t".Equals(json.Value)) return false;
                    double? time = json.ReadAsDouble();
                    if (time == null || double.IsNaN(time.Value) || double.IsInfinity(time.Value)) return false;
                    if (!json.Read() || !"frame".Equals(json.Value)) return false;
                    if (!json.Read() || json.TokenType != JsonToken.StartObject) return false;
                    // The frame runs from the brace just read to the one before the line's own.
                    int start = json.LinePosition - 1, end = line.TrimEnd().Length - 1;
                    if (end <= start || line[end] != '}') return false;
                    t = time.Value;
                    frame = line.Substring(start, end - start);
                    return true;
                }
            }
            catch (Exception e) when (e is JsonException || e is OverflowException || e is FormatException)
            {
                return false;
            }
        }
    }

    /// Lines made one after the other, read as a file is. Only what Recording needs: one character at a time.
    sealed class LinesReader : TextReader
    {
        readonly IEnumerator<string> lines;
        string line = "";
        int next;

        public LinesReader(IEnumerable<string> lines) { this.lines = lines.GetEnumerator(); }

        public override int Read()
        {
            if (next > line.Length || line.Length == 0)
            {
                if (!lines.MoveNext()) return -1;
                line = lines.Current;
                next = 0;
            }
            // The end of the line comes after its last character.
            return next < line.Length ? line[next++] : End();
        }

        int End() { next++; return '\n'; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) lines.Dispose();
            base.Dispose(disposing);
        }
    }

    /// A part of a flight that plays again and again. Both in seconds.
    sealed class Loop
    {
        /// Shorter, it would be more silence than flight.
        public const double Shortest = 1.0;
        public readonly double From, To;
        public Loop(double from, double to) { From = Math.Max(0.0, from); To = Math.Max(From + Shortest, to); }
    }

    /// Plays a recording once, from its start or from a chosen moment to its end, to our own UDP port. Stops by itself at the end, or when live
    /// game data arrives.
    sealed class ReplaySender : IDisposable
    {
        /// Shorter than the time between two frames, so a frame never waits long and none is left out.
        const int PeriodMs = 10;
        /// How long the port must be quiet first, in seconds: the plugin counts the frames of the last second, and the
        /// last ones of a demo must not pass for live data.
        const double QuietFirst = 1.2;
        /// Frames a second that are not ours, above which the game's live data arrives too.
        const double Strangers = 10;
        /// A computer that slept, or was busy, goes on from where it was: past this delay, in seconds, it does not catch up.
        const double LongestDelay = 1.0;

        /// The silence before the flight goes on from a chosen moment, in seconds. Past Effects.SeenGap, a change is not taken for
        /// something that just happened: landing in the middle of a jump gives no launch kick.
        const double Break = 0.6;
        /// It starts this long before the chosen moment, in seconds: an effect picked at its very start is then felt whole.
        const double Before = 0.5;

        readonly string path;
        readonly Func<double> framesPerSec;
        readonly LoopbackSender sender;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Queue<double> sent = new Queue<double>();   // when each frame of the last second left
        volatile Recording recording;
        volatile bool disposed;
        volatile Track[] tracks;
        volatile Loop loop;
        // Only the timer's thread uses these.
        double startedAt, due;
        string frame;
        // Read by the page while the timer writes them.
        long positionMs, lengthMs, playingSinceMs = -1, wantedMs = -1;

        /// Null while it plays. Once it stopped by itself, the sentence that says why; it sends nothing more.
        public volatile string StoppedBecause;

        /// Starts at once, 'from' that many seconds into the flight. 'framesPerSec' reads how many frames reach the plugin's port each second, these included.
        public ReplaySender(int port, string path, Func<double> framesPerSec, double from = 0.0)
        {
            if (from > 0) PlayFrom(from);
            this.path = path;
            this.framesPerSec = framesPerSec;
            sender = new LoopbackSender(port, PeriodMs, Next);
        }

        /// Where the replay is, and how long it lasts, in seconds.
        public double Position { get { return Interlocked.Read(ref positionMs) / 1000.0; } }
        public double Length { get { return Interlocked.Read(ref lengthMs) / 1000.0; } }

        /// What this flight plays, and when. Null until the file is read.
        public Track[] Tracks { get { return tracks; } }

        /// Its frames are leaving: the file is read, and the port was quiet.
        public bool Playing { get { return Interlocked.Read(ref playingSinceMs) >= 0; } }

        /// Seconds since the first frame left, or 0 before it.
        public double SecondsPlaying
        {
            get
            {
                long since = Interlocked.Read(ref playingSinceMs);
                return since < 0 ? 0.0 : (clock.ElapsedMilliseconds - since) / 1000.0;
            }
        }

        /// Goes on from this moment, in seconds, forward or back. The last one asked for wins.
        public void PlayFrom(double seconds)
        {
            Interlocked.Exchange(ref wantedMs, (long)(Math.Max(0.0, seconds) * 1000));
        }

        /// The part that repeats, or null for none. It starts exactly at its start.
        public Loop Loop { set { loop = value; } }

        public void Dispose()
        {
            disposed = true;
            // A long file may still be read for its length: the page must not wait for it.
            recording?.Cancel();
            sender.Dispose();
            recording?.Dispose();
        }

        /// The packet for this tick, or null when no frame is due.
        byte[] Next()
        {
            if (StoppedBecause != null || disposed) return null;
            double now = clock.Elapsed.TotalSeconds;
            if (recording == null) { StoppedBecause = Try(Open); return null; }
            long wanted = Interlocked.Exchange(ref wantedMs, -1);
            if (wanted >= 0)
            {
                StoppedBecause = Try(() => MoveTo(Math.Min(wanted / 1000.0, Length) - Before));
                Interlocked.Exchange(ref positionMs, (long)(due * 1000));
                // Finding the moment took its own time, in a long flight.
                startedAt = clock.Elapsed.TotalSeconds + Break - due;
                return null;
            }
            bool playing = playingSinceMs >= 0;
            if (!playing && now < QuietFirst) return null;
            while (sent.Count > 0 && now - sent.Peek() > 1.0) sent.Dequeue();
            if (framesPerSec() > sent.Count + Strangers)
            {
                StoppedBecause = T("Replay stopped: live game data arrived, and the two would mix.");
                return null;
            }
            if (!playing)
            {
                startedAt = now - due;
                Interlocked.Exchange(ref playingSinceMs, (long)(now * 1000));
            }
            double late = now - startedAt - due;
            if (late < 0) return null;
            if (late > LongestDelay) startedAt += late;
            byte[] packet = Encoding.UTF8.GetBytes(frame);
            sent.Enqueue(now);
            Interlocked.Exchange(ref positionMs, (long)(due * 1000));
            bool more = recording.Next(out due, out frame);
            Loop part = loop;
            // A moment the player has just chosen comes first.
            if (part != null && (!more || due > part.To)) Interlocked.CompareExchange(ref wantedMs, (long)((part.From + Before) * 1000), -1);
            else if (!more) StoppedBecause = T("Replay finished: the whole flight was played.");
            return packet;
        }

        /// Reads the file once for its length and for what it plays, then opens it again on its first frame. Null when it can play, or why not.
        string Open()
        {
            using (recording = new Recording(path))
            {
                // Dispose may have come just before the line above, and found nothing to cancel.
                if (disposed) return null;
                double last = 0.0;
                var timeline = new Timeline();
                while (recording.Next(out due, out frame))
                {
                    timeline.Add(Encoding.UTF8.GetBytes(frame), due);
                    last = due;
                }
                Interlocked.Exchange(ref lengthMs, (long)(last * 1000));
                tracks = timeline.Finish();
            }
            return Rewind();
        }

        /// Opens the file on its first frame. Null when it can play, or why not.
        string Rewind()
        {
            recording.Dispose();
            recording = new Recording(path);
            if (disposed) return null;
            return recording.Next(out due, out frame) ? null : T("This file holds no recorded flight. Choose one made with Record, in the bridge window.");
        }

        /// Makes the first frame at or after this moment the next one to leave. A compressed file is only read forward, so
        /// going back starts it again.
        string MoveTo(double seconds)
        {
            string problem = seconds < due || frame == null ? Rewind() : null;
            while (problem == null && !disposed && due < seconds)
                if (!recording.Next(out due, out frame)) problem = T("Replay finished: the whole flight was played.");
            return problem;
        }

        /// Runs what reads the file. Null when it went well, or the sentence for the page.
        static string Try(Func<string> read)
        {
            try { return read(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return T("Could not open the flight: {0}", e.Message);
            }
        }
    }
}
