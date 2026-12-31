// The effects that outlast a frame, fed with frames as the bridge sends them and a time chosen by the test.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class EffectsTests
    {
        /// A frame as the plugin reads it from the bridge's JSON.
        static Dictionary<string, object> F(string json)
        {
            return Frame.Read(Encoding.UTF8.GetBytes(json));
        }

        [Fact]
        public void A_one_frame_death_plays_the_explosion()
        {
            var e = new Effects();
            e.Update(F("{\"derived\":{\"dead\":true}}"), 10.0);
            e.Update(F("{\"derived\":{\"dead\":false}}"), 10.05);
            Assert.InRange(e.Explosion(12.0), 0.49, 0.51);   // halfway through its 4 s
            Assert.Equal(0.0, e.Explosion(14.1));            // over
        }

        [Fact]
        public void A_death_during_an_explosion_is_folded_into_it_but_one_after_plays_again()
        {
            // The demo's Ship destruction then Death: hull at zero at 4 s, death 4.5 s later (DeadAt = 3.5).
            var e = new Effects();
            e.Update(F("{\"vehicle\":{\"state\":{\"health\":0.1}}}"), 3.95);
            e.Update(F("{\"vehicle\":{\"state\":{\"health\":0.0}}}"), 4.0);
            e.Update(F("{\"vehicle\":{\"state\":{\"health\":0.0}},\"derived\":{\"dead\":true}}"), 7.5);
            Assert.InRange(e.Explosion(7.6), 0.89, 0.91);   // still the first one: a death at 2.5 s was lost
            e.Update(F("{\"vehicle\":{\"state\":{\"health\":0.0}}}"), 7.55);
            e.Update(F("{\"vehicle\":{\"state\":{\"health\":0.0}},\"derived\":{\"dead\":true}}"), 8.5);
            Assert.InRange(e.Explosion(8.6), 0.02, 0.03);   // a new one
        }

        [Fact]
        public void Leaving_the_ship_is_not_an_explosion()
        {
            var e = new Effects();
            e.Update(F("{\"vehicle\":{\"state\":{\"health\":0.5}}}"), 1.0);
            e.Update(F("{\"vehicle\":{\"state\":{}}}"), 1.05);   // the hull is gone from the frame
            Assert.Equal(0.0, e.Explosion(1.5));
        }

        [Fact]
        public void The_hull_reaching_zero_plays_the_explosion()
        {
            var e = new Effects();
            e.Update(F("{\"vehicle\":{\"state\":{\"health\":0.2}}}"), 1.0);
            e.Update(F("{\"vehicle\":{\"state\":{\"health\":0.0}}}"), 1.05);
            Assert.True(e.Explosion(1.1) > 0);
        }

        static Dictionary<string, object> Locomotion(string state)
        {
            return F("{\"actor\":{\"state\":{\"locomotion\":\"ACTOR_LOCOMOTION_STATE_" + state + "\"}}}");
        }

        /// Twenty frames a second of one stance, from one time to another. Returns true when a change played.
        static bool Stay(Effects e, string state, double from, double to)
        {
            bool changed = false;
            for (double t = from; t < to; t += 0.05)
            {
                e.Update(Locomotion(state), t);
                changed |= e.StanceChange(t) > 0;
            }
            return changed;
        }

        [Fact]
        public void Standing_up_and_floating_out_each_play_one_change()
        {
            var e = new Effects();
            Assert.False(Stay(e, "SEATED", 0, 1));   // the first stance is not a change
            Assert.Equal("seated", e.Stance);
            Assert.True(Stay(e, "ON_FOOT", 1, 4));
            Assert.Equal("foot", e.Stance);
            Assert.Equal(0.0, e.StanceChange(4));    // over
            Assert.True(Stay(e, "EVA", 4, 7));
            Assert.Equal("eva", e.Stance);
        }

        [Fact]
        public void A_flicker_of_the_stance_switches_nothing()
        {
            var e = new Effects();
            Stay(e, "ON_FOOT", 0, 1);
            Assert.False(Stay(e, "EVA", 1, 1.2));    // a hop, 0.2 s
            Assert.Equal("foot", e.Stance);
            Assert.False(Stay(e, "ON_FOOT", 1.2, 2));
        }

        [Fact]
        public void A_loading_screen_or_a_feed_that_comes_back_is_not_a_change()
        {
            var e = new Effects();
            Stay(e, "SEATED", 0, 1);
            Assert.False(Stay(e, "UNSPECIFIED", 1, 2));
            Assert.Equal("", e.Stance);
            Assert.False(Stay(e, "ON_FOOT", 2, 3));
            Assert.Equal("foot", e.Stance);
            Assert.False(Stay(e, "SEATED", 10, 11)); // seven seconds without a frame
            Assert.Equal("seated", e.Stance);
        }

        static Dictionary<string, object> Flight(string gear, double height, double speed, string drive = "IDLE", string type = "SPACESHIP")
        {
            return F("{\"vehicle\":{\"state\":{\"name\":\"X\",\"type\":\"VEHICLE_TYPE_" + type + "\",\"flight\":{\"state\":{\"gear\":"
                + "\"VEHICLE_COMPONENT_DEPLOYMENT_STATE_" + gear + "\"},\"instruments\":{\"radar_altitude\":" + (int)height + ",\"speed\":" + (int)speed
                + "}},\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_" + drive + "\"}}}}");
        }

        /// Three seconds of the same flight. Returns the view at the end.
        static string Fly(Effects e, ref double t, Dictionary<string, object> frame, double seconds = 3)
        {
            for (double end = t + seconds; t < end; t += 0.05) e.Update(frame, t);
            return e.View;
        }

        [Fact]
        public void The_view_follows_take_off_flight_quantum_and_landing()
        {
            var e = new Effects();
            double t = 0;
            Assert.Equal("landing", Fly(e, ref t, Flight("DEPLOYED", 2, 0)));
            Assert.Equal("ship", Fly(e, ref t, Flight("RETRACTED", 5000, 300)));
            Assert.Equal("quantum", Fly(e, ref t, Flight("RETRACTED", 0, 100, "ALIGNING")));
            Assert.Equal("quantum", Fly(e, ref t, Flight("RETRACTED", 0, 9000, "TRAVELING")));
            Assert.Equal("ship", Fly(e, ref t, Flight("RETRACTED", 0, 100, "COOLDOWN")));
            Assert.Equal("landing", Fly(e, ref t, Flight("RETRACTED", 140, 60)));
            Assert.Equal("landing", Fly(e, ref t, Flight("RETRACTED", 180, 60)));   // the way out is higher
            Assert.Equal("ship", Fly(e, ref t, Flight("RETRACTED", 220, 60)));
            Assert.Equal("ship", Fly(e, ref t, Flight("RETRACTED", 180, 60)));
            Assert.Equal("ship", Fly(e, ref t, Flight("RETRACTED", 100, 400)));     // a fast low pass is not a landing
            Assert.Equal("ship", Fly(e, ref t, Flight("UNSPECIFIED", 1, 10, "OFF", "GROUND")));
            Assert.Equal("", Fly(e, ref t, Locomotion("ON_FOOT")));
        }

        [Fact]
        public void The_view_changes_once_and_not_for_a_flicker()
        {
            var e = new Effects();
            double t = 0;
            Fly(e, ref t, Flight("RETRACTED", 5000, 300));
            Assert.Equal(0.0, e.ViewChange(t));   // the first view is not a change
            Assert.Equal("ship", Fly(e, ref t, Flight("DEPLOYING", 5000, 300), 0.2));
            Assert.Equal("ship", Fly(e, ref t, Flight("RETRACTED", 5000, 300), 1));
            Assert.Equal(0.0, e.ViewChange(t));
            Assert.Equal("landing", Fly(e, ref t, Flight("DEPLOYED", 5000, 300), 0.6));
            Assert.InRange(e.ViewChange(t), 0.1, 0.5);
            Fly(e, ref t, Flight("DEPLOYED", 5000, 300), 2);
            Assert.Equal(0.0, e.ViewChange(t));   // over
        }

        [Fact]
        public void A_hit_opens_the_combat_view_until_the_fight_is_over()
        {
            var e = new Effects();
            double t = 0;
            Fly(e, ref t, Flight("RETRACTED", 5000, 300));
            var hit = Flight("RETRACTED", 5000, 300);
            hit["derived.hit_annunciator_active"] = 1.0;
            Fly(e, ref t, hit, 0.06);   // a single light is enough
            Assert.Equal("combat", Fly(e, ref t, Flight("RETRACTED", 5000, 300), 1));
            Assert.Equal("ship", e.ViewFrom);
            Assert.Equal("combat", Fly(e, ref t, Flight("RETRACTED", 5000, 300), 13));
            Assert.Equal("ship", Fly(e, ref t, Flight("RETRACTED", 5000, 300), 4));
        }

        [Fact]
        public void A_key_holds_its_view_until_it_is_pressed_again_or_the_ship_is_left()
        {
            var e = new Effects();
            double t = 0;
            Fly(e, ref t, Flight("RETRACTED", 5000, 300));
            e.Choose("systems", t);
            Assert.Equal("systems", e.View);
            Assert.True(e.ViewChange(t) > 0);
            Assert.Equal("systems", Fly(e, ref t, Flight("RETRACTED", 0, 100, "ALIGNING")));
            e.Choose("systems", t);
            Assert.Equal("quantum", e.View);
            e.Choose("combat", t);
            Assert.Equal("", Fly(e, ref t, Locomotion("ON_FOOT")));
            e.Choose("combat", t);   // no ship, nothing to hold
            Assert.Equal("ship", Fly(e, ref t, Flight("RETRACTED", 5000, 300)));
            Assert.Equal("", e.Choice);
        }

        [Fact]
        public void Without_auto_the_view_stays_on_flight_until_a_key_is_pressed()
        {
            var e = new Effects { AutoViews = false };
            double t = 0;
            Assert.Equal("ship", Fly(e, ref t, Flight("DEPLOYED", 2, 0)));
            e.Choose("quantum", t);
            Assert.Equal("quantum", Fly(e, ref t, Flight("DEPLOYED", 2, 0)));
        }

        [Fact]
        public void Leaving_and_taking_the_seat_change_the_view_and_the_stance_on_the_same_frame()
        {
            var e = new Effects();
            var seated = F("{\"vehicle\":{\"state\":{\"name\":\"X\"}},\"actor\":{\"state\":{\"locomotion\":\"ACTOR_LOCOMOTION_STATE_SEATED\"}}}");
            double t = 0;
            Fly(e, ref t, seated);
            foreach (var frame in new[] { Locomotion("ON_FOOT"), seated, Locomotion("EVA"), seated })
                for (double end = t + 3; t < end; t += 0.05)
                {
                    e.Update(frame, t);
                    Assert.Equal(e.Stance == "seated" ? "ship" : "", e.View);
                    Assert.Equal(0.0, e.ViewChange(t));   // one change, the stance's
                }
        }

        static Dictionary<string, object> Heart(string rate)
        {
            return F("{\"actor\":{\"vitals\":{\"heart_rate\":" + rate + "}}}");
        }

        [Fact]
        public void The_heart_beats_at_its_rate_and_never_jumps_when_the_rate_changes()
        {
            var e = new Effects();
            int beats = 0;
            double last = 0;
            // A minute at a rate that climbs from 60 to 120: 90 beats.
            for (int i = 0; i <= 1200; i++)
            {
                double t = i * 0.05;
                e.Update(Heart((60 + t).ToString(System.Globalization.CultureInfo.InvariantCulture)), t);
                double p = e.Heartbeat(t), step = p - last;
                if (step < 0) { beats++; step += 1; }
                Assert.InRange(step, 0, 0.11);
                last = p;
            }
            Assert.InRange(beats, 89, 90);
        }

        [Fact]
        public void No_heart_rate_is_no_heartbeat_and_a_mad_one_is_no_strobe()
        {
            var e = new Effects();
            e.Update(F("{}"), 0);
            Assert.Equal(0.0, e.Heartbeat(0.1));
            e.Update(Heart("6000"), 1);
            e.Update(Heart("6000"), 1.05);
            Assert.InRange(e.Heartbeat(1.05), 0.19, 0.21);   // 240 a minute, not 6000
        }

        static Dictionary<string, object> G(string g)
        {
            return F("{\"vehicle\":{\"state\":{\"flight\":{\"instruments\":{\"g_meter\":{\"current\":" + g + "}}}}}}");
        }

        [Fact]
        public void Normal_flying_never_strains_the_sight()
        {
            var e = new Effects();
            for (int i = 0; i < 100; i++) e.Update(G(i % 2 == 0 ? "4.9" : "-1.9"), i * 0.05);
            Assert.Equal(0.0, e.GStrain);
        }

        [Fact]
        public void A_sudden_pull_fades_the_sight_and_never_flashes()
        {
            var e = new Effects();
            e.Update(G("1"), 0.0);
            double last = 0;
            for (int i = 1; i <= 80; i++)
            {
                // Two seconds of 12 G, then an instant -12 G.
                e.Update(G(i <= 40 ? "12" : "-12"), i * 0.05);
                Assert.InRange(System.Math.Abs(e.GStrain - last), 0.0, 0.0501);
                last = e.GStrain;
                if (i == 40) Assert.Equal(1.0, last, 6);
            }
        }

        [Fact]
        public void A_gap_in_the_feed_or_a_missing_g_makes_no_jump()
        {
            var e = new Effects();
            e.Update(G("12"), 0.0);
            e.Update(G("12"), 60.0);
            Assert.InRange(e.GStrain, 0.2, 0.26);
            for (int i = 1; i <= 20; i++) e.Update(F("{\"vehicle\":{\"state\":{}}}"), 60.0 + i * 0.05);   // out of the ship
            Assert.Equal(0.0, e.GStrain, 6);
        }

        [Fact]
        public void Two_impacts_within_half_a_second_are_one_impact()
        {
            var e = new Effects();
            e.Update(F("{\"derived\":{\"hit_shield\":true}}"), 5.0);
            e.Update(F("{\"derived\":{\"hit_hull\":true}}"), 5.3);
            // Still the first impact, 0.4 s into its 1.2 s, and it now reached the hull.
            Assert.InRange(e.Hit(5.4), 0.32, 0.35);
            Assert.True(e.HitHull);
        }

        [Fact]
        public void Impacts_further_apart_are_two_impacts()
        {
            var e = new Effects();
            e.Update(F("{\"derived\":{\"hit_hull\":true}}"), 5.0);
            e.Update(F("{\"derived\":{\"hit_shield\":true}}"), 5.6);
            Assert.InRange(e.Hit(5.7), 0.07, 0.10);
            Assert.False(e.HitHull);
        }

        [Fact]
        public void Idle_to_travelling_starts_the_jump()
        {
            var e = new Effects();
            e.Update(F("{\"vehicle\":{\"state\":{\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_IDLE\"}}}}"), 1.0);
            e.Update(F("{\"vehicle\":{\"state\":{\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_TRAVELING\"}}}}"), 1.05);
            Assert.True(e.Jump(1.5) > 0);
        }

        [Fact]
        public void A_feed_that_starts_mid_jump_gives_no_flash()
        {
            var e = new Effects();
            e.Update(F("{\"vehicle\":{\"state\":{\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_TRAVELING\"}}}}"), 1.0);
            Assert.Equal(0.0, e.Jump(1.5));
        }

        static Dictionary<string, object> Drive(string state, double spool = 0, double calibration = 0)
        {
            return F("{\"vehicle\":{\"state\":{\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_" + state + "\",\"spool_ratio\":"
                + spool.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"calibration_ratio\":"
                + calibration.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}}}}");
        }

        [Fact]
        public void The_charge_grows_then_falls_silent_when_the_drive_is_ready()
        {
            var e = new Effects();
            e.Update(Drive("IDLE", 1, 0), 1.0);
            Assert.Equal(0.0, e.JumpCharge);   // ready, but going nowhere
            e.Update(Drive("ALIGNING", 0.5, 0.1), 1.1);
            Assert.InRange(e.JumpCharge, 0.29, 0.31);
            e.Update(Drive("ALIGNING", 1, 0.8), 1.2);
            Assert.InRange(e.JumpCharge, 0.89, 0.91);
            e.Update(Drive("ALIGNING", 1, 1), 1.3);
            Assert.Equal(0.0, e.JumpCharge);
            e.Update(Drive("TRAVELING", 0.5, 0.5), 1.4);
            Assert.Equal(0.0, e.JumpCharge);
        }

        /// What a tester read in the game on 2026-12-29: the state stays IDLE while the spool goes from 0 to 1.
        [Fact]
        public void The_charge_grows_while_the_game_still_says_idle()
        {
            var e = new Effects();
            double t = 1;
            e.Update(Drive("IDLE", 0, 0), t);
            Assert.Equal(0.0, e.JumpCharge);
            for (int i = 1; i < 100; i++)
            {
                e.Update(Drive("IDLE", i / 100.0, 0), t += 0.05);
                Assert.InRange(e.JumpCharge, i / 100.0 - 0.001, i / 100.0 + 0.001);
            }
            e.Update(Drive("IDLE", 1, 0), t += 0.05);
            Assert.Equal(0.0, e.JumpCharge);   // ready
        }

        [Fact]
        public void A_spool_that_stands_still_or_falls_is_not_a_charge()
        {
            var e = new Effects();
            e.Update(Drive("IDLE", 0.6, 0), 1.0);
            Assert.Equal(0.0, e.JumpCharge);   // the feed begins here: nobody saw it rise
            e.Update(Drive("IDLE", 0.7, 0), 1.05);
            Assert.True(e.JumpCharge > 0);
            e.Update(Drive("IDLE", 0.7, 0), 1.3);
            Assert.True(e.JumpCharge > 0);     // a short pause between two steps
            e.Update(Drive("IDLE", 0.7, 0), 1.7);
            Assert.Equal(0.0, e.JumpCharge);
            e.Update(Drive("IDLE", 0.8, 0), 1.75);
            e.Update(Drive("IDLE", 0.4, 0), 1.8);
            Assert.Equal(0.0, e.JumpCharge);
        }

        [Theory]
        [InlineData("COOLDOWN", 0.05, true)]
        [InlineData("IDLE", 0.05, true)]
        [InlineData("OFF", 0.05, false)]        // the drive was lost
        [InlineData("COOLDOWN", 5.0, false)]    // no frames for five seconds: nobody saw it end
        public void The_end_of_a_travel_is_an_arrival(string after, double wait, bool arrives)
        {
            var e = new Effects();
            e.Update(Drive("TRAVELING"), 1.0);
            Assert.Equal(0.0, e.JumpArrival(1.0));
            e.Update(Drive(after), 1.0 + wait);
            Assert.Equal(arrives, e.JumpArrival(1.0 + wait + 0.6) > 0);
            Assert.Equal(0.0, e.JumpArrival(1.0 + wait + 1.3));   // once, then over
        }

        /// The end of a real jump, a Zeus Mk II recorded on 2026-12-29: ready for a third of a second, then 9.8 s of cooldown, while the
        /// spool fills in 8.7. The plugin once waited for a cooldown right after the travel, and never played it in the game.
        [Fact]
        public void The_cooldown_fades_as_the_game_fills_the_drive_again()
        {
            var e = new Effects();
            e.Update(Drive("TRAVELING", 1, 1), 66.01);
            Assert.Equal(0.0, e.JumpCooldown);
            for (double t = 66.06; t < 66.36; t += 0.05) e.Update(Drive("IDLE", 1, 1), t);
            Assert.True(e.JumpArrival(66.3) > 0);
            Assert.Equal(0.0, e.JumpCooldown);
            e.Update(Drive("COOLDOWN", 0, 0), 66.37);
            Assert.Equal(1.0, e.JumpCooldown);
            Assert.InRange(e.JumpArrival(66.37), 0.2, 0.3);   // the same arrival, not a second one
            e.Update(Drive("COOLDOWN", 0.6, 0), 71.6);
            Assert.InRange(e.JumpCooldown, 0.39, 0.41);
            e.Update(Drive("COOLDOWN", 1, 0), 75.1);
            Assert.Equal(0.1, e.JumpCooldown);                // full, but not ready yet: a trace of it stays
            e.Update(Drive("IDLE", 1, 0), 76.2);
            Assert.Equal(0.0, e.JumpCooldown);
        }

        static Dictionary<string, object> Boost(bool on)
        {
            return F("{\"vehicle\":{\"state\":{\"flight\":{\"instruments\":{\"boost\":{\"engaged\":" + (on ? "true" : "false") + "}}}}}}");
        }

        [Fact]
        public void The_boost_kicks_once_as_it_starts()
        {
            var e = new Effects();
            e.Update(Boost(false), 1.0);
            Assert.Equal(0.0, e.BoostKick(1.0));
            e.Update(Boost(true), 1.05);
            Assert.True(e.BoostKick(1.1) > 0);
            for (double t = 1.1; t < 3.0; t += 0.05) e.Update(Boost(true), t);
            Assert.Equal(0.0, e.BoostKick(1.4));   // held: no second kick
            e.Update(Boost(false), 3.0);
            e.Update(Boost(true), 3.05);
            Assert.True(e.BoostKick(3.1) > 0);
        }

        [Fact]
        public void A_boost_that_stutters_or_was_already_on_gives_no_kick()
        {
            var e = new Effects();
            e.Update(Boost(true), 1.0);
            Assert.Equal(0.0, e.BoostKick(1.05));
            e.Update(Boost(false), 1.1);
            e.Update(Boost(true), 1.15);
            e.Update(Boost(false), 1.2);
            e.Update(Boost(true), 1.45);
            Assert.Equal(0.0, e.BoostKick(1.45));  // still the kick of 1.15, over by now
        }

        static Dictionary<string, object> Gear(string state) { return Flight(state, 0, 0); }

        [Fact]
        public void The_gear_kicks_rumbles_and_kicks_when_it_locks()
        {
            var e = new Effects();
            e.Update(Gear("DEPLOYED"), 1.0);
            Assert.Equal(0.0, e.GearKick(1.0));
            e.Update(Gear("RETRACTING"), 1.05);
            Assert.True(e.GearKick(1.1) > 0 && e.GearMoving(1.1));
            Assert.Equal(0.0, e.GearKick(1.4));   // one kick, the rumble goes on
            for (double t = 1.1; t < 2.0; t += 0.05) e.Update(Gear("RETRACTING"), t);
            Assert.True(e.GearMoving(2.0));
            Assert.Equal(0.0, e.GearKick(2.0));
            e.Update(Gear("RETRACTED"), 2.05);
            Assert.True(e.GearKick(2.1) > 0);
            Assert.False(e.GearMoving(2.1));
        }

        [Fact]
        public void A_slow_gear_rumbles_until_it_locks()
        {
            var e = new Effects();
            e.Update(Gear("RETRACTED"), 1.0);
            for (double t = 1.05; t < 9.0; t += 0.05)
            {
                e.Update(Gear("DEPLOYING"), t);
                Assert.True(e.GearMoving(t));
            }
            e.Update(Gear("DEPLOYED"), 9.0);
            Assert.True(e.GearKick(9.1) > 0);
            Assert.False(e.GearMoving(9.1));
        }

        static Dictionary<string, object> ShipGear(string ship, string state)
        {
            var f = Gear(state);
            f["vehicle.state.class_name"] = ship;
            return f;
        }

        /// The gear moves for so many seconds, then locks. Returns when the last kick came, counted from the start; -1 for none.
        static double LastKick(Effects e, ref double t, string ship, string from, string moving, string locked, double seconds)
        {
            e.Update(ShipGear(ship, from), t);
            double start = t += 0.05, last = -1;
            bool on = true;
            for (; t < start + seconds + 1; t += 0.05)
            {
                e.Update(ShipGear(ship, t < start + seconds ? moving : locked), t);
                bool kick = e.GearKick(t + 0.001) > 0;
                if (kick && !on) { Assert.True(last < 0, "more than one last kick"); last = t - start; }
                on = kick;
            }
            return last;
        }

        [Fact]
        public void The_last_kick_comes_early_once_the_ship_s_gear_is_known()
        {
            var e = new Effects();
            double t = 1;
            Assert.InRange(LastKick(e, ref t, "ZEUS", "RETRACTED", "DEPLOYING", "DEPLOYED", 4.67), 4.6, 4.8);
            Assert.InRange(LastKick(e, ref t, "ZEUS", "DEPLOYED", "RETRACTING", "RETRACTED", 4.67), 4.6, 4.8);   // the other way is learned apart
            Assert.InRange(LastKick(e, ref t, "ZEUS", "RETRACTED", "DEPLOYING", "DEPLOYED", 4.67), 3.2, 3.4);
            Assert.InRange(LastKick(e, ref t, "HULL", "RETRACTED", "DEPLOYING", "DEPLOYED", 7), 6.9, 7.1);       // another ship
            Assert.InRange(LastKick(e, ref t, "ZEUS", "RETRACTED", "DEPLOYING", "DEPLOYED", 4.67), 3.2, 3.4);
            Assert.InRange(LastKick(e, ref t, "ZEUS", "DEPLOYED", "RETRACTING", "RETRACTED", 4.67), 4.2, 4.4);   // up, a smaller lead
            // Too quick for an early kick.
            LastKick(e, ref t, "DART", "RETRACTED", "DEPLOYING", "DEPLOYED", 0.8);
            Assert.InRange(LastKick(e, ref t, "DART", "RETRACTED", "DEPLOYING", "DEPLOYED", 0.8), 0.75, 0.9);
        }

        [Fact]
        public void A_gear_turned_back_halfway_teaches_nothing()
        {
            var e = new Effects();
            double t = 1;
            e.Update(ShipGear("ZEUS", "RETRACTED"), t);
            for (t = 1.05; t < 3; t += 0.05) e.Update(ShipGear("ZEUS", "DEPLOYING"), t);
            for (; t < 5; t += 0.05) e.Update(ShipGear("ZEUS", "RETRACTING"), t);
            e.Update(ShipGear("ZEUS", "RETRACTED"), t);
            Assert.True(e.GearKick(t + 0.05) > 0);
            t += 1;
            e.Update(ShipGear("ZEUS", "DEPLOYED"), t);
            Assert.InRange(LastKick(e, ref t, "ZEUS", "DEPLOYED", "RETRACTING", "RETRACTED", 4.67), 4.6, 4.8);
        }

        [Fact]
        public void A_gear_nobody_saw_move_gives_nothing()
        {
            var e = new Effects();
            e.Update(Gear("DEPLOYING"), 1.0);         // the feed begins in the middle
            Assert.True(e.GearKick(1.0) == 0.0 && !e.GearMoving(1.0));
            var f = new Effects();
            f.Update(Gear("RETRACTED"), 1.0);
            f.Update(Gear("DEPLOYED"), 1.05);         // another ship, already on its gear
            Assert.Equal(0.0, f.GearKick(1.1));
            var g = new Effects();
            g.Update(Gear("RETRACTED"), 1.0);
            g.Update(Gear("DEPLOYING"), 1.05);
            g.Update(Gear("DEPLOYED"), 20.0);         // the feed was away as it locked
            Assert.Equal(0.0, g.GearKick(20.1));
        }

        [Fact]
        public void The_demo_jump_gives_charge_silence_launch_and_arrival_once_each()
        {
            var e = new Effects();
            int stage = Enumerable.Range(0, DemoStages.StageCount).First(i => DemoStages.Stage(i).Name == "Quantum jump");
            double charged = -1, launched = -1, arrived = -1, before = -1;
            int launches = 0, arrivals = 0;
            bool wasJump = false, wasArrival = false;
            for (double u = 0; u < DemoStages.Length(stage); u += 0.05)
            {
                e.Update(F(DemoStages.At(stage, u, u, before).ToJson(1)), u);
                before = u;
                bool jump = e.Jump(u) > 0, arrival = e.JumpArrival(u) > 0;
                if (e.JumpCharge > 0) charged = u;
                if (jump && !wasJump) { launched = u; launches++; }
                if (arrival && !wasArrival) { arrived = u; arrivals++; }
                wasJump = jump; wasArrival = arrival;
            }
            Assert.Equal(1, launches);
            Assert.Equal(1, arrivals);
            Assert.InRange(launched - charged, 0.45, 0.65);   // the silence that says ready
            Assert.InRange(arrived - launched, 7.9, 8.1);
        }
    }

    public class FrameTests
    {
        [Fact]
        public void A_cut_short_packet_is_not_a_frame()
        {
            Assert.Null(Frame.Read(Encoding.UTF8.GetBytes("{\"vehicle\":{\"state\":{\"health\":0.5")));
        }

        [Fact]
        public void Nested_values_become_dotted_paths_and_lists_keep_eight()
        {
            var f = Frame.Read(Encoding.UTF8.GetBytes("{\"a\":{\"b\":1,\"c\":[1,2,3,4,5,6,7,8,9]}}"));
            Assert.Equal(1.0, f["a.b"]);
            Assert.Equal(9.0, f["a.c.count"]);
            Assert.True(f.ContainsKey("a.c.7"));
            Assert.False(f.ContainsKey("a.c.8"));
        }

        [Fact]
        public void Effects_and_properties_read_values_the_same_way()
        {
            var f = Frame.Read(Encoding.UTF8.GetBytes("{\"yes\":true,\"one\":1,\"no\":false,\"nan\":NaN,\"big\":\"12\",\"word\":\"ON\"}"));
            double v;
            Assert.True(Frame.Flag(f, "yes"));
            Assert.True(Frame.Flag(f, "one"));
            Assert.False(Frame.Flag(f, "no"));
            Assert.False(Frame.Flag(f, "missing"));
            Assert.False(Frame.TryNumber(f, "nan", out v));    // not a number: an effect ignores it, a property reads 0
            Assert.Equal(0.0, Frame.Number(f, "nan"));
            Assert.Equal(12.0, Frame.Number(f, "big"));
            Assert.Equal("ON", Frame.Text(f, "word"));
            Assert.Equal("", Frame.Text(f, "one"));
        }
    }
}
