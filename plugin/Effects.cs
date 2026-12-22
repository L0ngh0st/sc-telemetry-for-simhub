// The effects that outlast a single frame: explosion, impact and quantum jump.
// No lock and no clock here: Feed calls these under its own lock, with its own time. Tests give their own time.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;

namespace StarCitizenTelemetry
{
    sealed class Effects
    {
        const double JumpSeconds = 1.0;       // length of the flash when a quantum jump starts
        const double ExplosionSeconds = 4.0;  // length of the explosion effect
        const double HitSeconds = 1.2;        // length of the impact effect
        const double HitGap = 0.5;            // steady fire restarts the effect twice a second at most, never a strobe

        double jumpAt = -1.0;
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
        }

        /// 0 to 1 over four seconds, once per explosion. 0 when there is none.
        public double Explosion(double now) { return Progress(explodedAt, ExplosionSeconds, now); }
        /// 0 to 1 over one second when a quantum jump starts. 0 the rest of the time.
        public double Jump(double now) { return Progress(jumpAt, JumpSeconds, now); }
        /// 0 to 1 over 1.2 seconds for each impact. 0 when there is none.
        public double Hit(double now) { return Progress(hitAt, HitSeconds, now); }
        /// The last impact reached the hull, not only the shield.
        public bool HitHull { get { return hitHull; } }
        /// front, back, left, right, or empty when the ship does not tell.
        public string HitSide { get { return hitSide; } }

        /// Starts the explosion when the pilot dies, or when the hull falls to zero. The death flag lasts a
        /// single frame, so it is remembered here. The hull must be present in the frame: leaving the ship
        /// also makes it disappear, and that is not an explosion.
        void WatchExplosion(Dictionary<string, object> flat, double now)
        {
            object v;
            bool dead = IsTrue(flat, "derived.dead");
            double health = flat.TryGetValue("vehicle.state.health", out v) && v is double ? (double)v : -1.0;
            bool start = (dead && !wasDead) || (health >= 0 && health <= 0.001 && lastHealth > 0.001);
            wasDead = dead;
            lastHealth = health;
            bool running = explodedAt >= 0 && now - explodedAt < ExplosionSeconds;
            if (start && !running) explodedAt = now;
        }

        /// Starts the jump flash when the drive goes from spooling to travelling. A feed that begins in the
        /// middle of a jump gives no flash.
        void WatchJump(Dictionary<string, object> flat, double now)
        {
            object v;
            string state = flat.TryGetValue("vehicle.state.quantum_travel.state", out v) ? v as string ?? "" : "";
            bool travelling = state.EndsWith("TRAVELING", StringComparison.Ordinal);
            if (travelling && lastQuantum.Length > 0 && !lastQuantum.EndsWith("TRAVELING", StringComparison.Ordinal)) jumpAt = now;
            lastQuantum = state;
        }

        /// Starts the impact effect when shield or hull drops, or when the ship's hit light comes on.
        /// Damage that follows within the gap completes the same impact instead of starting another.
        void WatchHit(Dictionary<string, object> flat, double now)
        {
            string side = StruckSide(flat);
            bool hull = IsTrue(flat, "derived.hit_hull"), light = IsTrue(flat, "derived.hit_annunciator_active");
            bool damage = hull || IsTrue(flat, "derived.hit_shield");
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
            object v;
            int count = flat.TryGetValue("vehicle.state.shields.faces.count", out v) && v is double ? (int)(double)v : 0;
            string[] names = { "front", "back", "left", "right" };
            var faces = new double[count == 2 || count == 4 ? count : 0];
            for (int i = 0; i < faces.Length; i++)
                faces[i] = flat.TryGetValue("vehicle.state.shields.faces." + i, out v) && v is double ? (double)v : 0.0;
            string side = "";
            double most = 0.0005;
            for (int i = 0; i < faces.Length && faces.Length == lastFaces.Length; i++)
                if (lastFaces[i] - faces[i] > most) { most = lastFaces[i] - faces[i]; side = names[i]; }
            lastFaces = faces;
            return side;
        }

        static bool IsTrue(Dictionary<string, object> flat, string path)
        {
            object v;
            return flat.TryGetValue(path, out v) && v is bool && (bool)v;
        }

        static double Progress(double startedAt, double seconds, double now)
        {
            double p = startedAt < 0 ? 1.0 : (now - startedAt) / seconds;
            return p >= 1.0 ? 0.0 : Math.Max(0.001, p);
        }
    }
}
