// The effects that outlast a single frame: explosion, impact, quantum jump, G strain and leaving or taking a seat.
// No lock and no clock here: Feed calls these under its own lock, with its own time. Tests give their own time.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;

namespace StarCitizenTelemetry
{
    sealed class Effects
    {
        const double JumpSeconds = 1.0;       // length of the flash when a quantum jump starts
        const double ArrivalSeconds = 1.2;    // length of the braking effect when the travel ends
        const double CooldownLeast = 0.1;     // the spool is full a second before the cooldown ends: it stays at this until the drive is ready
        const double SpoolGap = 0.5;          // in IDLE, the spool counts as filling this long after it last rose
        const double ChargeReady = 0.995;     // spool and calibration this full: ready to jump, so the charge falls silent
        public const double SeenGap = 0.5;           // after this long without a frame, a change was not seen as it happened: no effect, and the stance
                                              // and the view are taken as found
        const double LongestStep = 0.25;      // the strain and the heart never move further than this at once, in seconds: a gap is not a jump
        const double GearKickSeconds = 0.18;  // the short kick as the gear starts to move, and as it locks
        const double GearMoveSeconds = 20.0;  // the rumble lasts until the last kick. This only ends it if the game never says "locked"
        // The game says "locked" this long after the gear is felt to stop, up and down: one tester, on a Zeus Mk II.
        const double GearEarlyUp = 0.4, GearEarlyDown = 1.4;
        const double GearLeast = 0.6;         // an early kick never comes sooner than this after the start: it would run into the first one
        const double BoostKickSeconds = 0.25; // the kick as the boost starts
        const double BoostGap = 0.5;          // a boost that stutters, with its reserve empty, kicks twice a second at most
        const double ExplosionSeconds = 4.0;  // length of the explosion effect
        const double HitSeconds = 1.2;        // length of the impact effect
        const double HitGap = 0.5;            // steady fire restarts the effect twice a second at most, never a strobe

        // Where the pilot's sight starts to go, and where it is gone. The game does not send this, so these are guesses
        // until a recorded flight; 5 G is where the HUD's G dial turns amber.
        public const double DarkFrom = 5.0, DarkFull = 8.0;
        public const double RedFrom = -2.0, RedFull = -4.0;
        const double StrainSeconds = 1.0;     // from normal sight to none, at the fastest: a fade, never a flash
        const double RecoverSeconds = 2.0;    // and back

        const double StanceSeconds = 1.5;     // length of the change from ship to foot to spacewalk
        const double StanceHold = 0.3;        // a new stance must last this long, so a flicker does not switch the screens

        const double ViewSeconds = 1.2;       // length of the change from one view of the HUD to another
        const double ViewIn = 0.3, ViewOut = 1.5;   // how long a moment must last to open its view, and to give way to the ship again
        // Close to the ground and slow enough to be landing, in metres and m/s. Guesses, until recorded landings. The way
        // out is higher than the way in, so hovering at the limit does not flip the view.
        const double LandingHeight = 150.0, LandingHeightOut = 200.0, LandingSpeed = 150.0;

        const double FightSeconds = 15.0;     // a fight goes on this long after the last hit or missile

        double lastFrameAt = -1.0;            // when the frame before this one arrived. Under 0: there was none

        // What the flight asks for, the key the player pressed ("" is auto), and what the HUD shows of the two.
        string moment = "", nextMoment = "", choice = "", view = "", viewFrom = "";
        double nextMomentAt, threatAt = -1.0, viewChangedAt = -1.0;
        string stance = "", nextStance = "";
        double nextStanceAt, stanceChangedAt = -1.0;
        double beat, beatsPerSecond;
        double strain;
        double jumpAt = -1.0;
        double arrivedAt = -1.0;
        double jumpCharge, jumpCooldown;
        double lastSpool, spoolRoseAt = -1.0; // spoolRoseAt under 0: the spool is not filling
        double gearKickAt = -1.0, gearMovedAt = -1.0;
        double boostKickAt = -1.0;
        bool wasBoosting;
        string lastGear = "";
        bool gearMoves;
        // How long each ship's gear takes, down and up, once seen from start to end. The game does not send it.
        readonly Dictionary<string, double> gearTimes = new Dictionary<string, double>();
        string gearRun = "";                  // the ship and the way its gear goes. Empty: this move teaches nothing
        double gearRunAt;
        bool gearKicked;                      // the last kick already came, ahead of the game's word
        string lastQuantum = "";
        double explodedAt = -1.0;
        bool wasDead;
        double lastHealth;
        double hitAt = -1.0;
        bool hitHull, wasHitLight;
        string hitSide = "";
        double[] lastFaces = new double[0];

        /// Reads one frame that arrived at 'now' (seconds).
        public void Update(Dictionary<string, object> frame, double now)
        {
            WatchExplosion(frame, now);
            WatchHit(frame, now);
            WatchJump(frame, now);
            WatchGear(frame, now);
            WatchBoost(frame, now);
            WatchStrain(frame, now);
            WatchStance(frame, now);
            WatchView(frame, now);
            WatchHeart(frame, now);
            lastFrameAt = now;
        }

        /// The frame before this one is recent, so what differs between the two happened now.
        bool Followed(double now) { return lastFrameAt >= 0 && now - lastFrameAt <= SeenGap; }

        /// Seconds since the last frame, for what moves with time: never less than 0, never more than LongestStep.
        double Step(double now) { return lastFrameAt < 0 ? 0.0 : Math.Min(LongestStep, Math.Max(0.0, now - lastFrameAt)); }

        /// 0 to 1 over four seconds, once per explosion. 0 when there is none.
        public double Explosion(double now) { return Progress(explodedAt, ExplosionSeconds, now); }
        /// 0 to 1 over one second when a quantum jump starts. 0 the rest of the time.
        public double Jump(double now) { return Progress(jumpAt, JumpSeconds, now); }
        /// 0 to 1 while the drive spools up, then while it aligns: spool and calibration together. Back to 0 once both are full: silence means ready.
        public double JumpCharge { get { return jumpCharge; } }
        /// 0 to 1 over 1.2 seconds when a quantum travel ends. 0 the rest of the time.
        public double JumpArrival(double now) { return Progress(arrivedAt, ArrivalSeconds, now); }
        /// 1 falling to 0 over the cooldown of the drive, as the game fills its spool again. 0 as soon as the drive is ready, and the rest of the time.
        public double JumpCooldown { get { return jumpCooldown; } }
        /// 0 to 1 over 0.18 seconds as the landing gear starts to move, and again as it locks. 0 the rest of the time.
        public double GearKick(double now) { return Progress(gearKickAt, GearKickSeconds, now); }
        /// The landing gear is moving, until its last kick.
        public bool GearMoving(double now) { return gearMovedAt >= 0 && now - gearMovedAt < GearMoveSeconds; }
        /// 0 to 1 over 0.25 seconds as the boost starts. 0 the rest of the time.
        public double BoostKick(double now) { return Progress(boostKickAt, BoostKickSeconds, now); }
        /// 0 to 1 over 1.2 seconds for each impact. 0 when there is none.
        public double Hit(double now) { return Progress(hitAt, HitSeconds, now); }
        /// The last impact reached the hull, not only the shield.
        public bool HitHull { get { return hitHull; } }
        /// front, back, left, right, or empty when the ship does not tell.
        public string HitSide { get { return hitSide; } }

        /// What the G-force does to the pilot's sight, an estimate: 0 to 1 darkens (blackout), 0 to -1 reddens (redout).
        public double GStrain { get { return strain; } }

        /// seated, foot, eva (a spacewalk), or empty when the game does not say.
        public string Stance { get { return stance; } }
        /// 0 to 1 over 1.5 seconds when the stance changes. 0 the rest of the time.
        public double StanceChange(double now) { return Progress(stanceChangedAt, StanceSeconds, now); }

        /// What the HUD shows beside the ship: ship, landing, quantum, combat or systems. Empty out of a ship.
        public string View { get { return view; } }
        /// 0 to 1 over 1.2 seconds when the view changes. 0 the rest of the time.
        public double ViewChange(double now) { return Progress(viewChangedAt, ViewSeconds, now); }
        /// The view that is leaving while ViewChange runs.
        public string ViewFrom { get { return viewFrom; } }
        /// The view the player holds: ship, quantum, combat or systems. Empty when the HUD follows the flight.
        public string Choice { get { return choice; } }
        /// False: without a choice of the player, the HUD stays on plain flight.
        public bool AutoViews = true;

        /// The player presses a key of the HUD. The key that is already held lets go: back to auto. So does leaving the ship.
        public void Choose(string wanted, double now)
        {
            choice = wanted == choice ? "" : wanted;
            ShowView(now);
        }

        void ShowView(double now)
        {
            if (moment.Length == 0) choice = "";
            string wanted = moment.Length == 0 ? "" : choice.Length > 0 ? choice : AutoViews ? moment : "ship";
            if (wanted == view) return;
            // Taking or leaving the seat has its own transition, StanceChange.
            if (wanted.Length > 0 && view.Length > 0) { viewFrom = view; viewChangedAt = now; }
            view = wanted;
        }

        /// Follows the flight: the quantum drive first, then a fight, then the ground, then plain flight.
        void WatchView(Dictionary<string, object> flat, double now)
        {
            string found = Moment(flat, now);
            if (found != nextMoment) { nextMoment = found; nextMomentAt = now; }
            // Out of the ship as fast as the stance, so the HUD changes once, on StanceChange.
            double hold = found == "ship" ? ViewOut : found == "" ? StanceHold : ViewIn;
            if (found != moment && (!Followed(now) || moment.Length == 0 || now - nextMomentAt >= hold)) moment = found;
            ShowView(now);
        }

        string Moment(Dictionary<string, object> flat, double now)
        {
            if (Frame.Text(flat, "vehicle.state.name").Length == 0 || stance == "foot" || stance == "eva") return "";
            string drive = Frame.Text(flat, "vehicle.state.quantum_travel.state");
            if (drive.EndsWith("_ALIGNING", StringComparison.Ordinal) || drive.EndsWith("_TRAVELING", StringComparison.Ordinal)) return "quantum";
            if (Frame.Flag(flat, "derived.hit_annunciator_active") || Frame.Flag(flat, "derived.missile_warning_active")) threatAt = now;
            if (threatAt >= 0 && now - threatAt < FightSeconds) return "combat";
            // A rover, a hover bike or a boat is always close to the ground.
            string type = Frame.Text(flat, "vehicle.state.type");
            if (type.EndsWith("_GROUND", StringComparison.Ordinal) || type.EndsWith("_GRAVLEV", StringComparison.Ordinal)
                || type.EndsWith("_BOAT", StringComparison.Ordinal)) return "ship";
            string gear = Frame.Text(flat, "vehicle.state.flight.state.gear");
            if (gear.EndsWith("_DEPLOYED", StringComparison.Ordinal) || gear.EndsWith("_DEPLOYING", StringComparison.Ordinal)
                || Frame.Flag(flat, "vehicle.state.flight.state.is_landed")) return "landing";
            double height;
            // With no ground below, the game sends the largest number it has (3.4e38), or 0.
            bool close = Frame.TryNumber(flat, "vehicle.state.flight.instruments.radar_altitude", out height) && height > 0
                && height < (moment == "landing" ? LandingHeightOut : LandingHeight)
                && Frame.Number(flat, "vehicle.state.flight.instruments.speed") < LandingSpeed;
            return close ? "landing" : "ship";
        }

        /// Follows the player from the seat to the ground to open space. The first stance of a feed is not a change.
        void WatchStance(Dictionary<string, object> flat, double now)
        {
            string sent = Frame.Text(flat, "actor.state.locomotion");
            string found = sent.EndsWith("_SEATED", StringComparison.Ordinal) ? "seated"
                : sent.EndsWith("_ON_FOOT", StringComparison.Ordinal) ? "foot"
                : sent.EndsWith("_EVA", StringComparison.Ordinal) ? "eva" : "";
            if (found != nextStance) { nextStance = found; nextStanceAt = now; }
            if (found == stance) return;
            if (!Followed(now)) { stance = found; return; }
            if (now - nextStanceAt < StanceHold) return;
            // From or to an unknown stance (a menu, a loading screen), nobody stood up or sat down.
            if (stance.Length > 0 && found.Length > 0) stanceChangedAt = now;
            stance = found;
        }

        /// 0 to 1 through each heartbeat, again and again at the player's heart rate. The beat is at 0. 0 without a heart rate.
        public double Heartbeat(double now) { return beatsPerSecond > 0 ? Beat(now) : 0.0; }

        double Beat(double now)
        {
            double at = beat + Step(now) * beatsPerSecond;
            return at - Math.Floor(at);
        }

        /// Keeps the place in the beat while the rate changes, so a faster heart never skips or stutters.
        void WatchHeart(Dictionary<string, object> flat, double now)
        {
            double rate;
            beat = Beat(now);
            // Over 240 a minute is not a heart: a wrong value must not become a strobe.
            beatsPerSecond = Frame.TryNumber(flat, "actor.vitals.heart_rate", out rate) && rate > 0 ? Math.Min(rate, 240.0) / 60.0 : 0.0;
        }

        /// Moves the strain towards what the present G asks for, slowly. No G in the frame (out of the ship) asks for none.
        void WatchStrain(Dictionary<string, object> flat, double now)
        {
            double g;
            if (!Frame.TryNumber(flat, "vehicle.state.flight.instruments.g_meter.current", out g)) g = 0.0;
            double target = g > DarkFrom ? Math.Min(1.0, (g - DarkFrom) / (DarkFull - DarkFrom))
                : g < RedFrom ? -Math.Min(1.0, (RedFrom - g) / (RedFrom - RedFull)) : 0.0;
            bool worse = target * strain >= 0 && Math.Abs(target) > Math.Abs(strain);
            double step = Step(now) / (worse ? StrainSeconds : RecoverSeconds);
            // From dark to red the sight first comes back to normal.
            if (target * strain < 0) target = 0.0;
            strain = strain < target ? Math.Min(target, strain + step) : Math.Max(target, strain - step);
        }

        /// Starts the explosion when the pilot dies, or when the hull falls to zero. The death flag lasts a
        /// single frame, so it is remembered here. The hull must be present in the frame: leaving the ship
        /// also makes it disappear, and that is not an explosion.
        void WatchExplosion(Dictionary<string, object> flat, double now)
        {
            bool dead = Frame.Flag(flat, "derived.dead");
            double health;
            if (!Frame.TryNumber(flat, "vehicle.state.health", out health)) health = -1.0;
            bool start = (dead && !wasDead) || (health >= 0 && health <= 0.001 && lastHealth > 0.001);
            wasDead = dead;
            lastHealth = health;
            bool running = explodedAt >= 0 && now - explodedAt < ExplosionSeconds;
            if (start && !running) explodedAt = now;
        }

        /// Starts the jump flash when the drive goes from spooling to travelling. A feed that begins in the
        /// middle of a jump gives no flash. Travelling to cooling down or ready is the arrival; travelling to off, or to no
        /// ship at all, is not: the drive or the ship was lost.
        void WatchJump(Dictionary<string, object> flat, double now)
        {
            string state = Frame.Text(flat, "vehicle.state.quantum_travel.state");
            bool travelling = state.EndsWith("TRAVELING", StringComparison.Ordinal);
            if (travelling && lastQuantum.Length > 0 && !lastQuantum.EndsWith("TRAVELING", StringComparison.Ordinal)) jumpAt = now;
            bool cooling = state.EndsWith("_COOLDOWN", StringComparison.Ordinal);
            bool arrived = (cooling || state.EndsWith("_IDLE", StringComparison.Ordinal))
                && lastQuantum.EndsWith("TRAVELING", StringComparison.Ordinal) && Followed(now);
            if (arrived) arrivedAt = now;
            double spool = Frame.Number(flat, "vehicle.state.quantum_travel.spool_ratio");
            double calibration = Frame.Number(flat, "vehicle.state.quantum_travel.calibration_ratio");
            bool charging = state.EndsWith("_ALIGNING", StringComparison.Ordinal) && Math.Min(spool, calibration) < ChargeReady;
            jumpCharge = charging ? Math.Max(0.0, Math.Min(1.0, (spool + calibration) / 2.0)) : 0.0;
            // In the game the drive spools up while it says IDLE, before any target (a tester, 2026-12-29). A spool that stands still is not a charge.
            bool idle = state.EndsWith("_IDLE", StringComparison.Ordinal);
            if (!idle || state != lastQuantum || !Followed(now) || spool < lastSpool) spoolRoseAt = -1.0;
            else if (spool > lastSpool) spoolRoseAt = now;
            if (idle && spoolRoseAt >= 0 && now - spoolRoseAt <= SpoolGap && spool < ChargeReady) jumpCharge = Math.Max(0.0, spool);
            lastSpool = spool;
            // In the game the drive says IDLE for a third of a second between the two, and the spool goes from 0 to 1 (recorded 2026-12-29).
            jumpCooldown = cooling ? Math.Max(CooldownLeast, Math.Min(1.0, 1.0 - spool)) : 0.0;
            lastQuantum = state;
        }

        /// Follows the landing gear: a kick when it starts to move, a kick when it locks, up or down. A gear found moving when
        /// the feed begins, or when the player takes the seat, gives no first kick. The first time, the last kick follows the game's word.
        /// From then on the ship's gear time is known, and the kick comes a little before it, when the gear is felt to stop.
        void WatchGear(Dictionary<string, object> flat, double now)
        {
            string gear = Frame.Text(flat, "vehicle.state.flight.state.gear");
            bool moving = gear.EndsWith("_DEPLOYING", StringComparison.Ordinal) || gear.EndsWith("_RETRACTING", StringComparison.Ordinal);
            bool locked = gear.EndsWith("_DEPLOYED", StringComparison.Ordinal) || gear.EndsWith("_RETRACTED", StringComparison.Ordinal);
            bool followed = lastGear.Length > 0 && Followed(now);
            if (!followed) gearRun = "";
            if (moving && gear != lastGear && followed)
            {
                string ship = Frame.Text(flat, "vehicle.state.class_name");
                // Turned back halfway, it takes less time than the whole way.
                gearRun = gearMoves || ship.Length == 0 ? "" : ship + gear;
                gearRunAt = now;
                gearKicked = false;
                gearKickAt = now;
                gearMovedAt = now;
            }
            double whole, early = gear.EndsWith("_DEPLOYING", StringComparison.Ordinal) ? GearEarlyDown : GearEarlyUp;
            if (moving && !gearKicked && gearRun.Length > 0 && gearTimes.TryGetValue(gearRun, out whole)
                && whole - early >= GearLeast && now - gearRunAt >= whole - early)
            {
                gearKicked = true;
                gearKickAt = now;
                gearMovedAt = -1.0;
            }
            if (locked && followed && gearMoves)
            {
                if (gearRun.Length > 0) gearTimes[gearRun] = now - gearRunAt;
                if (!gearKicked) gearKickAt = now;
            }
            if (!moving) { gearRun = ""; gearKicked = false; }
            if (!moving) gearMovedAt = -1.0;
            gearMoves = moving;
            lastGear = gear;
        }

        /// Starts the kick when the boost comes on. The game says so at once, while the push itself takes half a second to grow (recorded 2026-12-26).
        /// A boost found running when the feed begins gives no kick.
        void WatchBoost(Dictionary<string, object> flat, double now)
        {
            bool boosting = Frame.Flag(flat, "vehicle.state.flight.instruments.boost.engaged");
            if (boosting && !wasBoosting && Followed(now) && (boostKickAt < 0 || now - boostKickAt >= BoostGap)) boostKickAt = now;
            wasBoosting = boosting;
        }

        /// Starts the impact effect when shield or hull drops, or when the ship's hit light comes on.
        /// Damage that follows within the gap completes the same impact instead of starting another.
        void WatchHit(Dictionary<string, object> flat, double now)
        {
            string side = StruckSide(flat);
            bool hull = Frame.Flag(flat, "derived.hit_hull"), light = Frame.Flag(flat, "derived.hit_annunciator_active");
            bool damage = hull || Frame.Flag(flat, "derived.hit_shield");
            bool start = damage || (light && !wasHitLight);
            wasHitLight = light;
            if (!start) return;
            if (hitAt >= 0 && now - hitAt < HitGap)
            {
                hitHull |= hull;
                if (hitSide.Length == 0) hitSide = side;
                return;
            }
            hitAt = now;
            hitHull = hull;
            hitSide = side;
        }

        /// The shield side that lost the most since the last frame. Empty when the ship does not report sides,
        /// or when no side lost anything. Sides are sent as front, back, left, right, or as front, back.
        string StruckSide(Dictionary<string, object> flat)
        {
            int count = (int)Frame.Number(flat, "vehicle.state.shields.faces.count");
            string[] names = { "front", "back", "left", "right" };
            var faces = new double[count == 2 || count == 4 ? count : 0];
            double face;
            // A face with no usable number (NaN, missing, empty) names no side: NaN loses every comparison below.
            for (int i = 0; i < faces.Length; i++)
                faces[i] = Frame.TryNumber(flat, "vehicle.state.shields.faces." + i, out face) ? face : double.NaN;
            string side = "";
            double most = 0.0005;
            for (int i = 0; i < faces.Length && faces.Length == lastFaces.Length; i++)
                if (lastFaces[i] - faces[i] > most) { most = lastFaces[i] - faces[i]; side = names[i]; }
            lastFaces = faces;
            return side;
        }

        static double Progress(double startedAt, double seconds, double now)
        {
            double p = startedAt < 0 ? 1.0 : (now - startedAt) / seconds;
            return p >= 1.0 ? 0.0 : Math.Max(0.001, p);
        }
    }
}
