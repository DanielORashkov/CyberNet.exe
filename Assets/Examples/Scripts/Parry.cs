using UnityEngine;

namespace CyberNetExamples
{
    /// <summary>
    /// The parry: he presses towards the opponent at the very moment an attack lands. It takes nothing from him, he can act at
    /// once, and the attacker is thrown off balance long enough to be hit. Whoever presses too early or too late stands there
    /// without a guard and takes all of it: that is the difference to blocking.
    /// - It stops every punch, kick and fireball, high, low, from above or guard breaking, and the truck.
    /// - It doesn't stop what no guard stops: a throw and the harpoon. The vines come out of the floor: those only a guard stops.
    /// - Only standing, walking, running or crouching: not in the air, in an attack or in the middle of a dash.
    /// - One tap counts. Hammering on the key is no parry, and after a tap that met nothing the next one has to wait a moment.
    /// </summary>
    public class Parry : ExampleFeature
    {
        /// <summary>Fight frames a tap waits for the attack, the frame of the tap included. (Street Fighter III has 10 on the ground.)</summary>
        public const int Window = 10;
        /// <summary>After a tap that met nothing the next one counts only this many fight frames later. A parry makes the next tap count at once.</summary>
        public const int Lockout = 24;
        /// <summary>And he has to have let go of the direction for this long before: walking up to him is not a row of parries.</summary>
        public const int RestFrames = 6;
        /// <summary>Fight frames both stand still when it works, against a punch and against something that flew at him.</summary>
        public const int Freeze = 14, FreezeFlying = 8;
        /// <summary>Fight frames the attacker is open after that: enough for K or L, or for J and what follows it.</summary>
        public const int Stagger = 24;
        /// <summary>Super meter it brings (a bar is 1000).</summary>
        public const int Meter = 250;

        private static readonly Color Cyan = new Color(0.45f, 1f, 1f);
        /// <summary>Directions to look back at for the last tap.</summary>
        private const int LookBack = 12;

        /// <summary>Parries in this match so far.</summary>
        public int Count { get; private set; }
        /// <summary>Fight frames since he last tapped towards the opponent, and whether that tap counts (or came too soon after another).</summary>
        public int TapAge { get; private set; } = 999;
        public bool TapCounts { get; private set; }
        /// <summary>The fight frame (Fight.Now) of the last parry.</summary>
        public int LastAt { get; private set; } = -999;

        private int _tapTime, _rest = 99, _sinceCounted = 99;
        private bool _again;

        protected override void Begin() => GroundParentState.Parries = Parries;

        private void OnDestroy()
        {
            if (GroundParentState.Parries == (System.Func<PlayerNetwork, bool>)Parries) GroundParentState.Parries = null;
        }

        public override void RoundStarted()
        {
            _tapTime = GameSimulation.FramesStatic; // whatever he pressed before the round doesn't count
            TapAge = _rest = _sinceCounted = 999;
            TapCounts = _again = false;
        }

        private bool Forward => Me.direction.x * Me.flip > 0;

        public override void AfterFrame()
        {
            Notice();
            if (GameSimulation.Hitstop > 0) return; // both stand still: a tap in that time waits
            TapAge++;
            _sinceCounted++;
            _rest = Forward ? 0 : _rest + 1;
        }

        /// <summary>A new tap towards the opponent? Out of the fight's own list, so that even the shortest one is seen.</summary>
        private void Notice()
        {
            int time = NewestTap();
            if (time == _tapTime || time < 0) return;
            _tapTime = time;
            TapCounts = _again || _rest >= RestFrames && _sinceCounted >= Lockout;
            _again = false;
            TapAge = 0;
            if (TapCounts) _sinceCounted = 0;
        }

        private int NewestTap()
        {
            InputItemNetwork[] list = Me.inputBuffer.sequences;
            for (int i = 0, at = Me.inputBuffer.indexSequence; i < LookBack && list[at].time > 0; i++, at = (at + list.Length - 1) % list.Length)
            {
                Vector2Int way = InputDirectionTypes.GetDirectionValue(list[at].inputEnum);
                if (way.y == 0 && way.x * Me.flip > 0) return list[at].time;
            }
            return -1;
        }

        /// <summary>Asked by the fight (GroundParentState) when a hit has reached someone on his feet who isn't blocking it yet. True = it is dealt with.</summary>
        private bool Parries(PlayerNetwork who)
        {
            if (!On || who != Me || Me.health <= 0 || !GameSimulation.Run) return false;
            Notice();
            if (!TapCounts || TapAge >= Window) return false;
            bool punch = Foe.state == "Attack" && Foe.hitstop; // his own fist, not something he has thrown
            Count++;
            LastAt = Fight.Now;
            TapCounts = false;
            _again = true;

            Me.gotHit = false;
            GameSimulation.Hitstop = punch ? Freeze : FreezeFlying;
            Me.arcanaGauge = Mathf.Min(Me.playerStats.Arcana, Me.arcanaGauge + Meter);
            Me.CurrentState.EnterState(Me, "Idle");
            Me.sound = "Parry";
            if (punch) ThrowOff(Foe);
            CameraShake.Instance.Shake(new CameraShakerNetwork() { intensity = 8, timer = 0.1f });
            if (Fight.User.Skin != null)
            {
                Fight.User.Skin.ShowAction("PARRY", 0.6f, Cyan, 1.8f);
                Flare.Spawn(Fight.User, new Vector3((float)Me.position.x + 9f * Me.flip, (float)Me.position.y + 17f, 0f), Cyan, 34f, 16f);
            }
            return true;
        }

        /// <summary>
        /// The attacker reels as from a hit, but it takes nothing from him and is no hit of a combo: the state of being hit without
        /// its beginning. So everything that catches someone who is reeling catches him too.
        /// </summary>
        private static void ThrowOff(PlayerNetwork attacker)
        {
            bool air = attacker.position.y > DemonicsPhysics.GROUND_POINT;
            attacker.attackHurtNetwork = new AttackNetwork()
            {
                name = "Parry", moveName = "Parry", moveMaterial = "", attackSound = "", impactSound = "", hurtEffect = "",
                hitStun = Stagger, comboTimerStarter = ComboTimerStarterEnum.Yellow,
            };
            attacker.stunFrames = Stagger;
            attacker.comboTimerStarter = ComboTimerStarterEnum.Yellow;
            attacker.comboTimer = ComboTimerStarterTypes.GetComboTimerStarterValue(ComboTimerStarterEnum.Yellow);
            attacker.velocity = DemonVector2.Zero;
            attacker.pushbackDuration = attacker.knockback = 0;
            attacker.animationFrames = 0;
            attacker.canChainAttack = attacker.isAir = attacker.isCrouch = false;
            attacker.CurrentState.EnterState(attacker, air ? "HurtAir" : "Hurt", true);
        }

        /// <summary>He leans into it while both stand still.</summary>
        private void LateUpdate()
        {
            if (Fight == null || Me == null || Fight.User.Skin == null) return;
            if (Fight.Now - LastAt < Freeze && GameSimulation.Hitstop > 0) Fight.User.Skin.SetPose(new Vector2(1.05f, 0.95f), 13f);
        }
    }
}
