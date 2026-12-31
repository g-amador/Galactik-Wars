#region File Description
//-----------------------------------------------------------------------------
//GameplayScreen.cs
//
//Author: GNPA & STX
//Microsoft XNA Community Game Platform
//Copyright (C) Microsoft Corporation. All rights reserved.
//-----------------------------------------------------------------------------
#endregion

#region Using Statements
#endregion

namespace GalactikWars
{
    internal class GameVariables
    {
        #region Fields

        //camera variables
        public static float CameraHeight = 50000.0f;

        //zoom limits: without them the camera could reach the playfield plane
        //(or go below it) and the playfield could collapse to zero or negative
        public const float MinZoomHeight = 10000.0f;
        public const float MaxZoomHeight = 200000.0f;
        public const float MinPlayfieldSize = 10000.0f;
        public const float MaxPlayfieldSize = 100000.0f;

        //asteroid variables
        public const int NumAsteroids1 = 10;
        public const int NumAsteroids2 = NumAsteroids1 * 2;
        public const float AsteroidMinSpeed = 100.0f;
        public const float AsteroidMaxSpeed = 300.0f;
        public const int AsteroidSpeedIncrement = 500;
        public const float AsteroidSpeedAdjustment = 5.0f;
        public const float AsteroidBoundingSphereScale = 0.95f;  //95% size
        public const int Asteroid1Damage = 25;
        public const int Asteroid2Damage = 10;

        //large asteroids split into this many small ones when destroyed
        public const int AsteroidSplitCount = 2;

        //players constants
        public const int Shield = 100;
        public const int NumLives = 3;
        public const int NumRockets = 5;
        public const int RocketAmmo = 10;
        public const int NumBullets = 10;
        public const int NumAtomBombs = 2;
        //ammo trickles back over time, never above the escort loadout
        public const float RocketRefillSeconds = 10.0f;   //one rocket per interval
        public const float AtomBombRefillSeconds = 40.0f; //one atom bomb per interval
        public const int BulletDamage = 10;
        public const int RocketDamage = 20;
        public const float BulletSpeedAdjustment = 100.0f;
        //base delay between two bullets while the trigger is held; the
        //Gunner escort halves it
        public const float BulletFireInterval = 0.16f;
        public const float RocketSpeedAdjustment = 50.0f;
        public const float shipBoundingSphereScale = 0.5f;  //50% size
        public static int CurrentLevel = 0;

        //penalties/bonus constants
        public const int ShotPenalty = 1;
        public const int DeathPenalty = 100;
        public const int WarpPenalty = 50;
        public const int KillAsteroidBonus = 25;
        public const int KillShipBonus = 5000;

        //enemy and ally ships (phase 3)
        public const int NumEnemyShips = 3;            //red enemies active at a time
        public const float EnemySpawnSeconds = 6.0f;   //delay before a destroyed enemy returns
        public const float EnemySpawnDistance = 12000.0f;  //min spawn distance from the player
        public const float EnemyThrust = 240.0f;       //chase acceleration, units/s^2
        public const float EnemyTurnRate = 2.0f;       //radians per second
        public const float EnemyStandoff = 6000.0f;    //stop closing inside this range
        public const float EnemyFireRange = 30000.0f;
        public const int EnemyShipBonus = 500;
        public const int NumAllyShips = 1;
        //matched to the pilot's base thrust per frame so the escort can hold
        //its formation slot while the pilot strafes at full speed
        public const float AllyThrust = 360.0f;
        public const float AllyStandoff = 4500.0f;     //escort distance from the player
        public const float AllyMinDistance = 3200.0f;  //closest the escort may fly to the pilot
        public const float AllyFireRange = 35000.0f;

        //level 2+ Raptor-style wave levels (phase 3): the pilot strafes and
        //the waves dive in from above while the starfield plays out
        public const float RaptorThrust = 6.0f;            //strafe acceleration per frame
        public const float RaptorLimitX = 0.92f;           //fraction of PlayfieldSizeX
        public const float RaptorLimitY = 0.80f;           //fraction of PlayfieldSizeY
        public const float RaptorStartY = -0.45f;          //entry position, fraction of PlayfieldSizeY
        public const float WaveSpawnMargin = 1500.0f;      //how far above the top edge units appear
        public const float WaveEnemyFallSpeed = 80.0f;     //dive speed (units per frame)
        public const float WaveEnemyDrift = 0.02f;         //how strongly a diver tracks the pilot
        public const float WaveEnemyMaxDrift = 16.0f;      //cap on that tracking speed

        //per-hull wave manoeuvres (units per frame / radians per second):
        //the Wedge weaves, the Saucer swoops in and strafes before diving
        public const float WaveWeaveFrequency = 3.0f;
        public const float WaveWeaveAmplitude = 22.0f;
        public const float WaveSwoopHoldY = 0.30f;         //fraction of PlayfieldSizeY
        public const float WaveSwoopHoldSeconds = 2.2f;    //sweep time before the final dive
        public const float WaveSwoopDiveSpeed = 120.0f;
        public const float WaveSwoopSweepSpeed = 14.0f;

        public const float WaveAsteroidMinSpeed = 800.0f;
        public const float WaveAsteroidMaxSpeed = 1100.0f;

        //level boss (phase 3): a larger UFO (the Saucer hull), spawned as soon
        //as the starfield reaches the end of the level
        public const int BossHullIndex = 2;                //Saucer = UFO
        public const float BossScale = 4.0f;               //model size multiplier
        public const int BossShield = 400;                 //rockets still hurt, one hit no longer kills
        public const int NumBossBullets = 32;              //room for spread volleys
        public const int BossBonus = 5000;                 //score for a boss kill
        public const float BossSweepX = 0.70f;             //horizontal patrol limit, fraction of PlayfieldSizeX
        public const float BossPatrolSpeed = 68.0f;        //patrol speed, units per frame
        public const float BossArrivalSpeed = 90.0f;       //descent speed, units per frame
        public const float BossArrivalSnap = 40.0f;        //distance at which the descent ends
        public const float BossSpawnY = 0.90f;             //start height, fraction of PlayfieldSizeY (above the top edge)
        public const float BossHoldY = 0.55f;              //vertical centre, fraction of PlayfieldSizeY
        public const float BossBobY = 0.10f;               //vertical bob, fraction of PlayfieldSizeY
        public const float VictoryDelaySeconds = 4.0f;     //"You won!" stays up this long before the menu

        //ship-vs-ship shield collisions (phase 3): while both shields hold
        //the hulls bounce apart and drain power; when one shield gives in,
        //that ship blows up
        public const int ShipCollideDamage = 15;
        public const float ShipBounceSpeed = 60.0f;

        //playfield variables
        public static float PlayfieldSizeX = 35000f;
        public static float PlayfieldSizeY = 25000f;

        //the small-asteroid array also holds the pieces a destroyed large
        //asteroid splits into, so it needs extra slots beyond NumAsteroids2
        public const int NumAsteroid2Slots = NumAsteroids2 + 2 * NumAsteroids1;

        //Volume Variables
        public const float defaultMusicVolume = 0.25f;
        public const float defaultEffectsVolume = 0.25f;

        //General Aspect Options
        //the scrolling starfield is the Raptor-style level 2 background; it
        //starts at FirstScrollingLevel so level 1 keeps its static backdrop
        public static bool ScrollingBackgroundIsActive = true;
        public const int FirstScrollingLevel = 2;
        public const bool FlawToleranceOn = true;
        public const bool MouseVisible = true;
        public const bool MouseActive = true;
        public const bool FullScreen = false;
        public static bool _3D = false;

        //Default window size (the old XNA 800x480 was too small to show the
        //whole controls screen without cutting text off).
        public const int ScreenWidth = 1280;
        public const int ScreenHeight = 720;

        #endregion
    }
}
