#region File Description
//-----------------------------------------------------------------------------
//EscortProfile.cs
//
//The escort a pilot picks before a single-player run (phase 3). Every escort
//grants exactly one advantage to the pilot's loadout, so the pick changes how
//the run plays without touching the shared player stats.
//-----------------------------------------------------------------------------
#endregion

#region Using Statements
#endregion

namespace GalactikWars.Entities
{
    ///<summary>The formation an escort flies around its pilot.</summary>
    internal enum AllyFlightPattern
    {
        WingLeft,      //slot off the pilot's left wing
        WingRight,     //slot off the pilot's right wing
        WeaveAhead,    //sine sweep along the pilot's flank, leaning ahead
        Orbit,         //circles on the pilot's flank
        WingOuter,     //further-out flank slot, still beside the pilot
    }

    ///<summary>How an escort picks the enemy it shoots at.</summary>
    internal enum AllyTargeting
    {
        NearestToAlly,    //the closest enemy to the escort
        NearestToPlayer,  //the enemy pressing the pilot hardest
        Farthest,         //the most distant enemy in range (sniper)
    }

    ///<summary>
    ///The escort's own flying style: a formation slot and a gunnery habit.
    ///The pilot's advantages live on <see cref="EscortProfile"/>; this part
    ///only changes how the wingman behaves on screen.
    ///</summary>
    internal sealed class AllyBehavior
    {
        public AllyFlightPattern Pattern { get; }

        public AllyTargeting Targeting { get; }

        ///<summary>Seconds between two escort shots.</summary>
        public float FireInterval { get; }

        ///<summary>How far the escort will engage a target.</summary>
        public float FireRange { get; }

        ///<summary>Scales the escort's thrust so scouts keep up and heavies lag.</summary>
        public float SpeedScale { get; }

        public AllyBehavior(AllyFlightPattern pattern,
            AllyTargeting targeting, float fireInterval, float fireRange,
            float speedScale)
        {
            Pattern = pattern;
            Targeting = targeting;
            FireInterval = fireInterval;
            FireRange = fireRange;
            SpeedScale = speedScale;
        }
    }

    internal sealed class EscortProfile
    {
        #region Fields

        ///<summary>The escort's call sign, shown in the menu and on the HUD.</summary>
        public string Name { get; }

        ///<summary>The single advantage this escort grants, for the menu line.</summary>
        public string Advantage { get; }

        ///<summary>The hull model flown by the escort, catalogued as a p1 hull;
        ///gameplay swaps it into the pilot's team family with
        ///ShipProfile.ForTeam.</summary>
        public string AllyModelName { get; }

        //pilot loadout granted by the escort
        public int Shield { get; }
        public float ThrustScale { get; }
        public int Rockets { get; }
        public int AtomBombs { get; }

        ///<summary>Seconds between two bullets while the trigger is held.</summary>
        public float FireInterval { get; }

        ///<summary>How this escort flies and fights on its own.</summary>
        public AllyBehavior Ally { get; }

        #endregion

        #region Initialization

        private EscortProfile(string name, string advantage,
            string allyModelName, int shield, float thrustScale, int rockets,
            int atomBombs, float fireInterval, AllyBehavior ally)
        {
            Name = name;
            Advantage = advantage;
            AllyModelName = allyModelName;
            Shield = shield;
            ThrustScale = thrustScale;
            Rockets = rockets;
            AtomBombs = atomBombs;
            FireInterval = fireInterval;
            Ally = ally;
        }

        ///<summary>The unmodified loadout, used when no escort was picked.</summary>
        public static readonly EscortProfile Standard = new(
            "No escort", "standard loadout", "models/p1_saucer",
            GameVariables.Shield, 1.0f, GameVariables.RocketAmmo,
            GameVariables.NumAtomBombs, GameVariables.BulletFireInterval,
            new AllyBehavior(AllyFlightPattern.WingRight,
                AllyTargeting.NearestToAlly, 0.8f,
                GameVariables.AllyFireRange, 1.0f));

        ///<summary>The escorts offered on the selection screen, in menu order.</summary>
        public static readonly EscortProfile[] All =
        [
            //more shield: holds the pilot's left wing, shoots off attackers
            new("Guardian", "+50 shield", "models/p1_saucer",
                GameVariables.Shield + 50, 1.0f, GameVariables.RocketAmmo,
                GameVariables.NumAtomBombs, GameVariables.BulletFireInterval,
                new AllyBehavior(AllyFlightPattern.WingLeft,
                    AllyTargeting.NearestToPlayer, 0.9f,
                    GameVariables.AllyFireRange, 1.0f)),

            //faster: wide sweeping runs ahead of the pilot, quick trigger
            new("Scout", "+25% thrust", "models/p1_wedge",
                GameVariables.Shield, 1.25f, GameVariables.RocketAmmo,
                GameVariables.NumAtomBombs, GameVariables.BulletFireInterval,
                new AllyBehavior(AllyFlightPattern.WeaveAhead,
                    AllyTargeting.NearestToAlly, 0.6f, 32000.0f, 1.35f)),

            //more missiles: holds the outer flank and picks off distant targets
            new("Rocketeer", "+10 rockets", "models/p1_pencil",
                GameVariables.Shield, 1.0f, GameVariables.RocketAmmo + 10,
                GameVariables.NumAtomBombs, GameVariables.BulletFireInterval,
                new AllyBehavior(AllyFlightPattern.WingOuter,
                    AllyTargeting.Farthest, 1.3f, 45000.0f, 1.0f)),

            //more atom bombs: orbits the flank and hits what threatens the pilot
            new("Bombardier", "+2 atom bombs", "models/p1_wedge",
                GameVariables.Shield, 1.0f, GameVariables.RocketAmmo,
                GameVariables.NumAtomBombs + 2, GameVariables.BulletFireInterval,
                new AllyBehavior(AllyFlightPattern.Orbit,
                    AllyTargeting.NearestToPlayer, 1.1f, 32000.0f, 0.9f)),

            //faster normal shooting: right wing, aggressive fire
            new("Gunner", "double fire rate", "models/p1_pencil",
                GameVariables.Shield, 1.0f, GameVariables.RocketAmmo,
                GameVariables.NumAtomBombs,
                GameVariables.BulletFireInterval / 2.0f,
                new AllyBehavior(AllyFlightPattern.WingRight,
                    AllyTargeting.NearestToAlly, 0.45f,
                    GameVariables.AllyFireRange, 1.1f)),
        ];

        #endregion
    }
}
