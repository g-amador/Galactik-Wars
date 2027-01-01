#region File Description
//-----------------------------------------------------------------------------
//GameplayScreenSinglep.cs
//
//Author: GNPA & STX based on Microsoft "Make a Game in 60 minutes" tutorial
//Microsoft XNA Community Game Platform
//Copyright (C) Microsoft Corporation. All rights reserved.
//-----------------------------------------------------------------------------
#endregion

#region Using Statements
using GalactikWars.Entities;
using GalactikWars.Handlers;
using GalactikWars.Particles;
using GalactikWars.ScreenManager;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
#endregion

namespace GalactikWars.Screens
{
    ///<summary>
    ///This screen implements the actual game logic. It is just a
    ///placeholder to get the idea across: you'll probably want to
    ///put some more interesting gameplay in here!
    ///</summary>
    internal class GameplayScreenSinglePlayer : GameScreen
    {
        #region Fields

        private ContentManager content = null;

        //Objects to do sound/keyboard/Camera/Collision handling
        private readonly CollisionsHandler collisionsHandler = new();
        private SoundHandler soundHandler => ScreenManager.SoundHandler;
        private readonly CCamera camera = new();

        //asteroid variables
        private readonly Asteroid[] asteroid1List = new Asteroid[GameVariables.NumAsteroids1];
        private readonly Asteroid[] asteroid2List = new Asteroid[GameVariables.NumAsteroid2Slots];
        private int activeAsteroids = GameVariables.NumAsteroids1 + GameVariables.NumAsteroids2;
        private int asteroidSpeed = 0;

        //death/respawn timers
        private float respawnTimer = 0.0f;
        private float gameOverTimer = 0.0f;
        private bool returnedToMenu = false;

        //Visual components
        private ScrollingBackground myBackground;

        //scripted waves for the Raptor-style levels (level 2+, phase 3)
        private WaveDirector waveDirector = null;

        //level 1 picks one of the static space backdrops at random; the
        //scrolling starfield replaces them from level 2 onwards
        private const int SpaceBackgroundCount = 4;
        private readonly Texture2D[] spaceBackgrounds =
            new Texture2D[SpaceBackgroundCount];
        private Texture2D levelBackground = null;
        private Texture2D starfieldTexture = null;
        private Texture2D particlesTexture = null;

        private Model rocketModel = null;
        private Model bulletModel = null;
        private Model shieldModel = null;
        private readonly Model[] asteroidModels = null;
        private Matrix[] shieldTransforms = null;
        private Matrix[] bulletTransforms = null;
        private Matrix[] rocketTransforms = null;
        private Matrix[] asteroid1Transforms = null;
        private Matrix[] asteroid2Transforms = null;

        private SpriteBatch spriteBatch = null;
        private SpriteFont lucidaConsole = null;
        private SpriteFont font = null;

        //Player
        private readonly Player p = new();

        //the escort picked before the run: it grants the pilot's loadout
        //advantage (phase 3)
        private readonly EscortProfile escort;

        //the hull picked before the run: it also decides the pilot's team
        //color (phase 3)
        private readonly ShipProfile shipProfile;

        //held-trigger fire cooldown (the Gunner escort halves the interval)
        private float bulletCooldownTimer = 0.0f;

        //ammo trickles back over time up to the escort loadout
        private float rocketRefillTimer = 0.0f;
        private float atomRefillTimer = 0.0f;

        //enemy ships and the ally escort (phase 3)
        private readonly List<EnemyShip> enemyShips = [];
        private readonly EnemyShip allyShip = new();
        //enemies fly one of each hull, all in the opposite team's model family
        private readonly Model[] enemyShipModels = new Model[ShipProfile.HullCount];
        private readonly Matrix[][] enemyShipTransforms = new Matrix[ShipProfile.HullCount][];
        private Model allyShipModel = null;
        private Matrix[] allyShipTransforms = null;
        private float enemyRespawnTimer = 0.0f;
        private float allyRespawnTimer = 0.0f;
        //drives the escort's formation sweep/orbit
        private float allyPatternTime = 0.0f;

        //the level boss waits at the end of the starfield; its defeat shows
        //"You won!" for a moment and then returns to the main menu
        private EnemyShip bossShip = null;
        private bool bossSpawned = false;
        private bool bossPatrolActive = false;
        private float bossPatrolDirection = 1.0f;
        private bool gameWon = false;
        private float bossDefeatTimer = 0.0f;

        private Vector2 scorePosition = new(60, 110);
        private Vector2 shieldPosition = new(60, 90);
        private Vector2 remainingLivesPosition = new(60, 70);
        private Vector2 remainingAtomBombsPosition = new(60, 50);
        private Vector2 remainingAsteroidPosition = new(60, 30);
        private Vector2 levelPosition = new(60, 10);
        private Vector2 remainingRocketsPosition = new(60, 130);
        private Vector2 enemiesPosition = new(60, 150);
        private Vector2 escortPosition = new(60, 170);
        private Vector2 wavePosition = new(60, 190);
        private Vector2 bossPosition = new(60, 210);

        private readonly Random random = new();

        private float shipTrailX, shipTrailY;
        private float explosionX, explosionY;
        private readonly ParticleSystem particles = new();
        private readonly List<Particle> shipTrail = [];
        private readonly List<Particle> explosion = [];

        #endregion

        #region Properties

        ///<summary>
        ///The scrolling starfield is the level 2+ backdrop (the Raptor-style
        ///level); level 1 keeps the static, ship-following background.
        ///</summary>
        private bool UseScrollingBackground =>
            GameVariables.ScrollingBackgroundIsActive
            && GameVariables.CurrentLevel >= GameVariables.FirstScrollingLevel;

        ///<summary>
        ///Level 2+ is the Raptor-style level: fixed screen, strafing
        ///controls and waves diving in from above.
        ///</summary>
        private bool IsRaptorLevel => UseScrollingBackground;

        #endregion

        #region Initialization

        ///<summary>
        ///Constructor.
        ///</summary>
        public GameplayScreenSinglePlayer(ShipProfile ship, EscortProfile escort)
        {
            shipProfile = ship ?? ShipProfile.Default;
            this.escort = escort ?? EscortProfile.Standard;

            TransitionOnTime = TimeSpan.FromSeconds(1.5);
            TransitionOffTime = TimeSpan.FromSeconds(0.5);

            camera.Initialize(new Vector3(0.0f, 0.0f, GameVariables.CameraHeight), Vector3.Zero);

            GameVariables.CurrentLevel = 0;

            asteroidModels = new Model[2];

            //show asteroids 
            ResetAsteroids();
        }

        private Matrix[] SetupEffectDefaults(Model myModel)
        {
            Matrix[] absoluteTransforms = new Matrix[myModel.Bones.Count];
            myModel.CopyAbsoluteBoneTransformsTo(absoluteTransforms);

            foreach (ModelMesh mesh in myModel.Meshes)
            {
                foreach (BasicEffect effect in mesh.Effects)
                {
                    effect.EnableDefaultLighting();
                    //brighter ambient light so the models are not so dark
                    effect.AmbientLightColor = new Vector3(0.55f, 0.55f, 0.55f);
                    effect.Projection = camera.Projection;
                    effect.View = camera.View;
                }
            }
            return absoluteTransforms;
        }

        ///<summary>
        ///Load graphics content for the game.
        ///</summary>
        public override void LoadContent()
        {
            content ??= new ContentManager(ScreenManager.Game.Services, "assets");

            soundHandler.Load(content);
            soundHandler.PlayTrack(SoundHandler.BattleTrack);

            string shipModelName = shipProfile.ModelName;

            p.ship.Model = content.Load<Model>(shipModelName);

            p.ship.Transforms = SetupEffectDefaults(p.ship.Model);
            p.ship.IsActive = true;

            asteroidModels[0] = content.Load<Model>("models/asteroid1");
            asteroid1Transforms = SetupEffectDefaults(asteroidModels[0]);
            asteroidModels[1] = content.Load<Model>("models/asteroid2");
            asteroid2Transforms = SetupEffectDefaults(asteroidModels[1]);
            bulletModel = content.Load<Model>("models/pea_proj");
            bulletTransforms = SetupEffectDefaults(bulletModel);
            rocketModel = content.Load<Model>("models/p1_rocket");
            rocketTransforms = SetupEffectDefaults(rocketModel);
            shieldModel = content.Load<Model>("models/sphere");
            shieldTransforms = SetupEffectDefaults(shieldModel);

            //the static space backdrops (one is picked at random per level)
            //plus the scrolling starfield that takes over from level 2 onwards
            for (int i = 0; i < spaceBackgrounds.Length; i++)
            {
                spaceBackgrounds[i] = content.Load<Texture2D>(
                    "textures/Space_Background" + (i + 1));
            }

            ChooseSpaceBackground();

            if (GameVariables.ScrollingBackgroundIsActive)
            {
                myBackground = new ScrollingBackground();
                starfieldTexture = content.Load<Texture2D>("textures/starfield");

                //level 2+ flies the strip from its start to its end once,
                //then holds there while the level finishes
                myBackground.LoadContent(ScreenManager.GraphicsDevice,
                    starfieldTexture, true);
            }

            particlesTexture = content.Load<Texture2D>("textures/multicolored");

            lucidaConsole = content.Load<SpriteFont>("fonts/LucidaConsole");
            spriteBatch = ScreenManager.SpriteBatch;
            font = ScreenManager.Font;

            //the escort's advantage goes into the pilot's loadout, and the
            //escort flies its own hull
            p.ApplyEscort(escort);

            //enemy ships and the ally escort (phase 3): both fly the
            //model family of their own team, so the textures match the tint;
            //the enemies use all three hulls, one of each
            for (int i = 0; i < enemyShipModels.Length; i++)
            {
                string enemyModelName = ShipProfile.ForTeam(
                    ShipProfile.Create(i, true).ModelName,
                    !shipProfile.IsBlueTeam);

                enemyShipModels[i] = content.Load<Model>(enemyModelName);
                enemyShipTransforms[i] =
                    SetupEffectDefaults(enemyShipModels[i]);
            }

            allyShipModel = content.Load<Model>(
                ShipProfile.ForTeam(escort.AllyModelName, shipProfile.IsBlueTeam));
            allyShipTransforms = SetupEffectDefaults(allyShipModel);

            //the starting enemy squadron and the ally escort; level 2+ sends
            //its ships in through the WaveDirector instead
            if (!IsRaptorLevel)
            {
                for (int i = 0; i < GameVariables.NumEnemyShips; i++)
                {
                    SpawnEnemyShip();
                }
            }

            SpawnAllyShip();
        }

        ///<summary>
        ///Unload graphics content used by the game.
        ///</summary>
        public override void UnloadContent()
        {
            base.UnloadContent();

            soundHandler.UnLoad();

            //Visual components
            if (myBackground != null)
            {
                myBackground.UnLoadContent();
            }

            if (starfieldTexture != null)
            {
                starfieldTexture.Dispose();
            }

            for (int i = 0; i < spaceBackgrounds.Length; i++)
            {
                if (spaceBackgrounds[i] != null)
                {
                    spaceBackgrounds[i].Dispose();
                }
            }

            if (particlesTexture != null)
            {
                particlesTexture.Dispose();
            }

            content.Unload();
        }

        #endregion

        #region Auxiliar Functions

        ///<summary>
        ///Picks one of the static space backdrops at random. Called once the
        ///textures are loaded and again whenever a level restarts, so a run
        ///does not always open on the same sky.
        ///</summary>
        private void ChooseSpaceBackground()
        {
            if (spaceBackgrounds[0] == null)
            {
                return;
            }

            levelBackground = spaceBackgrounds[random.Next(spaceBackgrounds.Length)];
        }

        private void ResetAsteroids()
        {
            float xStart;
            float yStart;

            if (GameVariables.NumAsteroids1 + GameVariables.NumAsteroids2 != 0)
            {
                GameVariables.CurrentLevel += 1;
            }

            //every level gets a fresh backdrop; the starfield only kicks in
            //from level 2 onwards
            ChooseSpaceBackground();

            //a scrolling level starts its strip from the beginning again
            if (myBackground != null && UseScrollingBackground)
            {
                myBackground.ResetTraversal();
            }

            //level 2+ replaces the free-roaming asteroid field with scripted
            //waves diving in from above
            if (IsRaptorLevel)
            {
                ResetRaptorLevel();
                return;
            }

            waveDirector = null;

            for (int i = 0; i < GameVariables.NumAsteroids2; i++)
            {
                double angle = random.NextDouble() * 2 * Math.PI;

                if (i < GameVariables.NumAsteroids1)
                {
                    if (random.Next(2) == 0)
                    {
                        xStart = (float)-GameVariables.PlayfieldSizeX;
                    }
                    else
                    {
                        xStart = (float)GameVariables.PlayfieldSizeX;
                    }
                    yStart = (float)random.NextDouble() * GameVariables.PlayfieldSizeY;
                    asteroid1List[i].position = new Vector3(xStart, yStart, 0.0f);
                    asteroid1List[i].direction.X = -(float)Math.Sin(angle);
                    asteroid1List[i].direction.Y = (float)Math.Cos(angle);
                    asteroid1List[i].speed = GameVariables.AsteroidMinSpeed +
                       (float)random.NextDouble() * GameVariables.AsteroidMaxSpeed +
                       asteroidSpeed;
                    asteroid1List[i].isActive = true;
                    asteroid1List[i].isWave = false;
                }

                if (random.Next(2) == 0)
                {
                    xStart = (float)-GameVariables.PlayfieldSizeX;
                }
                else
                {
                    xStart = (float)GameVariables.PlayfieldSizeX;
                }
                yStart = (float)random.NextDouble() * GameVariables.PlayfieldSizeY;
                asteroid2List[i].position = new Vector3(xStart, yStart, 0.0f);
                asteroid2List[i].direction.X = -(float)Math.Sin(angle);
                asteroid2List[i].direction.Y = (float)Math.Cos(angle);
                asteroid2List[i].speed = GameVariables.AsteroidMinSpeed +
                   (float)random.NextDouble() * GameVariables.AsteroidMaxSpeed +
                   asteroidSpeed;
                asteroid2List[i].isActive = true;
                asteroid2List[i].isWave = false;
            }
        }

        ///<summary>
        ///Clears the free-roaming field and starts a fresh wave script, with
        ///the pilot in the lower third of the screen facing the incoming
        ///waves.
        ///</summary>
        private void ResetRaptorLevel()
        {
            for (int i = 0; i < asteroid1List.Length; i++)
            {
                asteroid1List[i].isActive = false;
                asteroid1List[i].isWave = false;
            }

            for (int i = 0; i < asteroid2List.Length; i++)
            {
                asteroid2List[i].isActive = false;
                asteroid2List[i].isWave = false;
            }

            activeAsteroids = 0;
            enemyShips.Clear();
            enemyRespawnTimer = 0.0f;

            waveDirector = new WaveDirector(GameVariables.CurrentLevel);
            bossShip = null;
            bossSpawned = false;
            bossPatrolActive = false;
            bossPatrolDirection = 1.0f;
            gameWon = false;
            bossDefeatTimer = 0.0f;
            rocketRefillTimer = 0.0f;
            atomRefillTimer = 0.0f;

            p.ship.Velocity = Vector3.Zero;
            p.ship.Rotation = MathHelper.Pi;
            p.ship.WrapEdges = false;
            p.ship.Position = new Vector3(0.0f,
                GameVariables.PlayfieldSizeY * GameVariables.RaptorStartY,
                0.0f);
        }

        ///<summary>
        ///Creates one wave unit. The director schedules them; the screen owns
        ///the actual models and asteroid slots.
        ///</summary>
        private void SpawnWaveUnit(WaveSpawn spawn)
        {
            switch (spawn.Kind)
            {
                case WaveSpawnKind.EnemyShip:
                    SpawnWaveEnemy(spawn.HullIndex, spawn.OffsetX);
                    break;

                case WaveSpawnKind.LargeAsteroid:
                    SpawnWaveAsteroid(asteroid1List, spawn.OffsetX);
                    break;

                case WaveSpawnKind.SmallAsteroid:
                    SpawnWaveAsteroid(asteroid2List, spawn.OffsetX);
                    break;
            }
        }

        ///<summary>
        ///Spawns a wave enemy at the top edge, nose down towards the pilot.
        ///</summary>
        private void SpawnWaveEnemy(int hullIndex, float offsetX)
        {
            int hull = Math.Clamp(hullIndex, 0, enemyShipModels.Length - 1);
            Model model = enemyShipModels[hull];

            EnemyShip enemy = new()
            {
                IsAlly = false,
                IsActive = true,
                IsWaveEnemy = true,
                //each hull flies its signature manoeuvre (dive/weave/swoop)
                Pattern = EnemyShip.PatternForHull(hull),
                Model = model,
                Transforms = enemyShipTransforms[hull],
                Shield = GameVariables.Shield,
                //stagger the opening shots between ships
                fireTimer = 1.2f + (float)random.NextDouble(),
                Position = new Vector3(
                    offsetX * GameVariables.PlayfieldSizeX * 0.85f,
                    GameVariables.PlayfieldSizeY + GameVariables.WaveSpawnMargin,
                    0.0f),
                Rotation = 0.0f,
                Velocity = new Vector3(0.0f,
                    -GameVariables.WaveEnemyFallSpeed, 0.0f),
                Radius = model.Meshes[0].BoundingSphere.Radius
                    * GameVariables.shipBoundingSphereScale * 2
            };

            enemyShips.Add(enemy);
        }

        ///<summary>
        ///Spawns a wave asteroid at the top edge, drifting down the screen.
        ///</summary>
        private void SpawnWaveAsteroid(Asteroid[] list, float offsetX)
        {
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].isActive)
                {
                    continue;
                }

                float angle = (float)(random.NextDouble() * 0.5 - 0.25);

                list[i].position = new Vector3(
                    offsetX * GameVariables.PlayfieldSizeX * 0.85f,
                    GameVariables.PlayfieldSizeY + GameVariables.WaveSpawnMargin,
                    0.0f);
                list[i].direction = new Vector3((float)Math.Sin(angle),
                    -(float)Math.Cos(angle), 0.0f);
                list[i].speed = GameVariables.WaveAsteroidMinSpeed +
                    (float)random.NextDouble() * GameVariables.WaveAsteroidMaxSpeed;
                list[i].isActive = true;
                list[i].isWave = true;

                activeAsteroids += 1;
                return;
            }
        }

        ///<summary>
        ///Spawns the level boss above the top of the screen: a UFO (the
        ///Saucer hull) scaled up, which then descends smoothly into its
        ///patrol line.
        ///</summary>
        private void SpawnBoss()
        {
            int hull = GameVariables.BossHullIndex;
            Model model = enemyShipModels[hull];
            float radius = model.Meshes[0].BoundingSphere.Radius
                * GameVariables.BossScale;

            bossShip = new EnemyShip
            {
                IsAlly = false,
                IsActive = true,
                IsBoss = true,
                IsWaveEnemy = false,
                Pattern = EnemyPattern.Swoop,
                PatternTime = 0.0f,
                Model = model,
                Transforms = enemyShipTransforms[hull],
                Shield = GameVariables.BossShield,
                //spread volleys need more than the normal bullet slots
                bulletList = new Bullet[GameVariables.NumBossBullets],
                Scale = GameVariables.BossScale,
                //start just above the visible top edge so the descent is
                //seen as it slides in from off-screen
                Position = new Vector3(0.0f,
                    GameVariables.PlayfieldSizeY * GameVariables.BossSpawnY
                        + radius,
                    0.0f),
                Rotation = 0.0f,
                Velocity = Vector3.Zero,
                fireTimer = 1.5f,
                Radius = radius,
            };

            enemyShips.Add(bossShip);
            bossSpawned = true;
            bossPatrolActive = false;
        }

        ///<summary>
        ///Runs the wave script, brings in the UFO boss as soon as the
        ///starfield reaches the end of the level, and ends the run with
        ///"You won!" and a return to the main menu once the boss blows up.
        ///</summary>
        private void UpdateWaveDirector(float delta)
        {
            if (!IsRaptorLevel || waveDirector == null || myBackground == null)
            {
                return;
            }

            //the boss is down: hold "You won!" for a moment, then go back
            //to the main menu instead of starting another level
            if (gameWon)
            {
                bossDefeatTimer -= delta;

                if (bossDefeatTimer <= 0.0f && !returnedToMenu)
                {
                    returnedToMenu = true;
                    LoadingScreen.Load(ScreenManager, true,
                        new BackgroundScreen(), new MainMenuScreen());
                }

                return;
            }

            bool fieldClear = CountActiveEnemies() == 0 && activeAsteroids == 0;

            waveDirector.Update(delta, myBackground.Progress, fieldClear,
                SpawnWaveUnit);

            if (bossSpawned)
            {
                if (bossShip == null || !bossShip.IsActive)
                {
                    gameWon = true;
                    bossDefeatTimer = GameVariables.VictoryDelaySeconds;
                }

                return;
            }

            //the boss flies in as soon as the strip reaches its end: the
            //level's waves are already through by then
            if (myBackground.IsComplete)
            {
                SpawnBoss();
            }
        }

        ///<summary>
        ///Keeps the pilot on the fixed level 2+ screen instead of letting the
        ///hull wrap around the free-roaming playfield.
        ///</summary>
        private void ClampRaptorPlayer()
        {
            float limitX = GameVariables.PlayfieldSizeX
                * GameVariables.RaptorLimitX;
            float limitY = GameVariables.PlayfieldSizeY
                * GameVariables.RaptorLimitY;

            float x = MathHelper.Clamp(p.ship.Position.X, -limitX, limitX);
            float y = MathHelper.Clamp(p.ship.Position.Y, -limitY, limitY);

            if (x != p.ship.Position.X)
            {
                p.ship.Velocity.X = 0.0f;
            }

            if (y != p.ship.Position.Y)
            {
                p.ship.Velocity.Y = 0.0f;
            }

            p.ship.Position = new Vector3(x, y, 0.0f);
        }

        ///<summary>Counts the active enemy squadron (the ally is not one).</summary>
        private int CountActiveEnemies()
        {
            int count = 0;

            foreach (EnemyShip enemy in enemyShips)
            {
                if (enemy.IsActive && !enemy.IsAlly)
                {
                    count += 1;
                }
            }

            return count;
        }

        private void shipRadius(Player p, float factor)
        {
            if (p.Shield > 0)
            {
                p.Radius = shieldModel.Meshes[0].BoundingSphere.Radius * factor;
            }
            else
            {
                p.Radius = p.ship.Model.Meshes[0].BoundingSphere.Radius
                        * GameVariables.shipBoundingSphereScale;
            }
        }

        ///<summary>
        ///Picks the enemy hull that is currently the least common in the
        ///squadron, so the three active enemies are one Pencil, one Wedge and
        ///one Saucer.
        ///</summary>
        private int ChooseEnemyHull()
        {
            int[] activePerHull = new int[enemyShipModels.Length];

            foreach (EnemyShip enemy in enemyShips)
            {
                if (!enemy.IsActive || enemy.IsAlly)
                {
                    continue;
                }

                for (int i = 0; i < enemyShipModels.Length; i++)
                {
                    if (enemy.Model == enemyShipModels[i])
                    {
                        activePerHull[i] += 1;
                        break;
                    }
                }
            }

            int bestHull = 0;

            for (int i = 1; i < activePerHull.Length; i++)
            {
                if (activePerHull[i] < activePerHull[bestHull])
                {
                    bestHull = i;
                }
            }

            return bestHull;
        }

        ///<summary>
        ///Spawns a enemy ship at a random spot comfortably away from the
        ///player.
        ///</summary>
        private void SpawnEnemyShip()
        {
            int hull = ChooseEnemyHull();
            Model model = enemyShipModels[hull];

            EnemyShip enemy = new()
            {
                IsAlly = false,
                IsActive = true,
                Model = model,
                Transforms = enemyShipTransforms[hull],
                Shield = GameVariables.Shield,
                //stagger the opening shots between ships
                fireTimer = 1.5f + (float)random.NextDouble()
            };

            do
            {
                enemy.Position = new Vector3(
                    (float)(random.NextDouble() * 2 - 1)
                        * GameVariables.PlayfieldSizeX * 0.9f,
                    (float)(random.NextDouble() * 2 - 1)
                        * GameVariables.PlayfieldSizeY * 0.9f,
                    0.0f);
            }
            while (Vector3.DistanceSquared(enemy.Position, p.ship.Position)
                < GameVariables.EnemySpawnDistance
                    * GameVariables.EnemySpawnDistance);

            enemy.Radius = model.Meshes[0].BoundingSphere.Radius
                * GameVariables.shipBoundingSphereScale * 2;

            enemyShips.Add(enemy);
        }

        ///<summary>
        ///Spawns (or respawns) the ally escort near the player.
        ///</summary>
        private void SpawnAllyShip()
        {
            allyShip.IsAlly = true;
            allyShip.IsActive = true;
            allyShip.Model = allyShipModel;
            allyShip.Transforms = allyShipTransforms;
            allyShip.Shield = GameVariables.Shield;
            allyShip.fireTimer = 1.0f;
            allyShip.Radius = allyShipModel.Meshes[0].BoundingSphere.Radius
                * GameVariables.shipBoundingSphereScale * 2;
            allyShip.Velocity = Vector3.Zero;
            allyPatternTime = 0.0f;
            allyShip.Position = AllyFormationTarget();
            allyShip.Rotation = p.ship.Rotation;

            allyRespawnTimer = 0.0f;
        }

        ///<summary>
        ///Steers the red enemies and the ally: enemies close in on the
        ///player with their guns locked on, while the ally escorts the
        ///player and shoots at the nearest enemy.
        ///</summary>
        private void SteerShips(GameTime gameTime)
        {
            float delta = (float)gameTime.ElapsedGameTime.TotalSeconds;

            foreach (EnemyShip enemy in enemyShips)
            {
                if (!enemy.IsActive || enemy.IsAlly)
                {
                    continue;
                }

                //the level boss patrols the upper screen with its hull's
                //attack pattern
                if (IsRaptorLevel && enemy.IsBoss)
                {
                    SteerRaptorBoss(enemy, delta);
                    continue;
                }

                //wave ships dive from above instead of chasing around the
                //free-roaming arena
                if (IsRaptorLevel && enemy.IsWaveEnemy)
                {
                    SteerRaptorEnemy(enemy, delta);
                    continue;
                }

                if (!p.ship.IsActive)
                {
                    continue;   //the player is down: the squadron drifts
                }

                Vector3 toPlayer = p.ship.Position - enemy.Position;
                float distance = toPlayer.Length();

                if (distance < 0.001f)
                {
                    continue;
                }

                //turn the nose towards the player (the nose is the
                //matrix-backward direction, like the player's ship)
                float desired = (float)Math.Atan2(toPlayer.X, -toPlayer.Y);
                float diff = desired - enemy.Rotation;

                while (diff > MathHelper.Pi)
                {
                    diff -= MathHelper.TwoPi;
                }

                while (diff < -MathHelper.Pi)
                {
                    diff += MathHelper.TwoPi;
                }

                enemy.Rotation += MathHelper.Clamp(diff,
                    -GameVariables.EnemyTurnRate * delta,
                    GameVariables.EnemyTurnRate * delta);

                //close in from afar, ease off inside the standoff ring
                if (distance > GameVariables.EnemyStandoff)
                {
                    enemy.Velocity += Vector3.Normalize(toPlayer)
                        * GameVariables.EnemyThrust * delta;
                }

                //fire along the nose when roughly on target and in range
                if (enemy.fireTimer <= 0.0f && Math.Abs(diff) < 0.35f
                    && distance < GameVariables.EnemyFireRange)
                {
                    if (enemy.ShootBullet())
                    {
                        soundHandler.PlayCue("tx0_fire1");
                    }

                    enemy.fireTimer = 0.9f + (float)random.NextDouble();
                }
            }

            //the ally escorts: each escort flies its own formation slot and
            //works its guns its own way (phase 3 escort behaviour)
            if (allyShip.IsActive)
            {
                allyPatternTime += delta;

                Vector3 formation = AllyFormationTarget();
                Vector3 toSlot = formation - allyShip.Position;

                if (p.ship.IsActive
                    && toSlot.LengthSquared() > 500.0f * 500.0f)
                {
                    allyShip.Velocity += Vector3.Normalize(toSlot)
                        * GameVariables.AllyThrust
                        * escort.Ally.SpeedScale * delta;

                    //the escort gets the same twin frontal bursts as the
                    //player's ship while it thrusts
                    EmitForwardThrusters(allyShip.Position,
                        allyShip.RotationMatrix,
                        allyShip.Model.Meshes[0].BoundingSphere.Radius);
                }
                else
                {
                    //settle into the slot instead of overshooting it
                    allyShip.Velocity *= 0.94f;
                }

                //keep a minimum gap from the pilot: if the escort has drifted
                //too close, ease it back out along the line between the hulls
                Vector3 awayFromPilot = allyShip.Position - p.ship.Position;
                float awaySq = awayFromPilot.LengthSquared();
                float minGap = GameVariables.AllyMinDistance;

                if (p.ship.IsActive && awaySq < minGap * minGap
                    && awaySq > 0.0001f)
                {
                    float closeFactor = 1.0f - (float)Math.Sqrt(awaySq) / minGap;

                    allyShip.Velocity += Vector3.Normalize(awayFromPilot)
                        * GameVariables.AllyThrust
                        * escort.Ally.SpeedScale * delta * closeFactor;
                }

                EnemyShip bestTarget = ChooseAllyTarget();

                //no target: look where the pilot is heading and hold fire
                Vector3 forward = new((float)Math.Sin(p.ship.Rotation),
                    -(float)Math.Cos(p.ship.Rotation), 0.0f);
                Vector3 aimTarget = (bestTarget != null)
                    ? bestTarget.Position
                    : p.ship.Position + forward * 10000.0f;

                Vector3 toAim = aimTarget - allyShip.Position;

                if (toAim.LengthSquared() > 0.001f)
                {
                    float desired = (float)Math.Atan2(toAim.X, -toAim.Y);
                    float diff = desired - allyShip.Rotation;

                    while (diff > MathHelper.Pi)
                    {
                        diff -= MathHelper.TwoPi;
                    }

                    while (diff < -MathHelper.Pi)
                    {
                        diff += MathHelper.TwoPi;
                    }

                    allyShip.Rotation += MathHelper.Clamp(diff,
                        -GameVariables.EnemyTurnRate * delta,
                        GameVariables.EnemyTurnRate * delta);

                    if (bestTarget != null && allyShip.fireTimer <= 0.0f
                        && Math.Abs(diff) < 0.35f)
                    {
                        if (allyShip.ShootBullet())
                        {
                            soundHandler.PlayCue("tx0_fire1");
                        }

                        allyShip.fireTimer = escort.Ally.FireInterval
                            * (0.9f + (float)random.NextDouble() * 0.2f);
                    }
                }
            }
        }

        ///<summary>
        ///Steers a level 2+ wave ship. Every hull flies its own manoeuvre
        ///(dive, weave or swoop), keeps its nose pointed down the screen and
        ///fires straight down rather than turning to chase the pilot, and
        ///leaves through the bottom of the screen (the caller retires it),
        ///so the waves always clear.
        ///</summary>
        private void SteerRaptorEnemy(EnemyShip enemy, float delta)
        {
            enemy.PatternTime += delta;

            //slide across the screen to line up with the pilot
            float drift = MathHelper.Clamp(
                (p.ship.Position.X - enemy.Position.X)
                    * GameVariables.WaveEnemyDrift,
                -GameVariables.WaveEnemyMaxDrift,
                GameVariables.WaveEnemyMaxDrift);

            float fallSpeed = -GameVariables.WaveEnemyFallSpeed;
            float sideSpeed = drift;

            switch (enemy.Pattern)
            {
                case EnemyPattern.Weave:
                    //the Wedge sweeps from side to side as it descends
                    sideSpeed = (float)Math.Sin(enemy.PatternTime
                        * GameVariables.WaveWeaveFrequency)
                        * GameVariables.WaveWeaveAmplitude
                        + drift * 0.4f;
                    fallSpeed *= 0.85f;
                    break;

                case EnemyPattern.Swoop:
                    //the Saucer drops to a hold line on the upper screen,
                    //strafes across the pilot's column, then dives out
                    float holdY = GameVariables.PlayfieldSizeY
                        * GameVariables.WaveSwoopHoldY;

                    if (!enemy.PatternHolding
                        && enemy.Position.Y <= holdY)
                    {
                        enemy.PatternHolding = true;
                        enemy.PatternTime = 0.0f;   //start the sweep clock
                    }

                    if (enemy.PatternHolding
                        && enemy.PatternTime
                            < GameVariables.WaveSwoopHoldSeconds)
                    {
                        fallSpeed = 0.0f;
                        sideSpeed = MathHelper.Clamp(
                            (p.ship.Position.X - enemy.Position.X) * 0.05f,
                            -GameVariables.WaveSwoopSweepSpeed,
                            GameVariables.WaveSwoopSweepSpeed);
                    }
                    else
                    {
                        fallSpeed = -GameVariables.WaveSwoopDiveSpeed;
                    }

                    break;
            }

            //wave ships never turn to face the pilot: they keep their nose
            //down the screen (rotation 0) and fire straight down along it
            if (enemy.Rotation != 0.0f)
            {
                enemy.Rotation = 0.0f;
            }

            if (p.ship.IsActive && enemy.fireTimer <= 0.0f)
            {
                if (enemy.ShootBullet())
                {
                    soundHandler.PlayCue("tx0_fire1");
                }

                enemy.fireTimer = 0.9f + (float)random.NextDouble();
            }

            //a wave ship always keeps moving, even while the pilot is down
            enemy.Velocity = new Vector3(sideSpeed, fallSpeed, 0.0f);
        }

        ///<summary>
        ///Steers the UFO boss. It first descends smoothly from above the
        ///screen, then patrols horizontally across the upper screen and turns
        ///around near the map edge, picking a random initial direction. It
        ///never rotates, and fires an eight-way ring every 2 s.
        ///</summary>
        private void SteerRaptorBoss(EnemyShip boss, float delta)
        {
            boss.PatternTime += delta;

            float sweepX = GameVariables.PlayfieldSizeX
                * GameVariables.BossSweepX;
            float centerY = GameVariables.PlayfieldSizeY
                * GameVariables.BossHoldY;
            float bobY = GameVariables.PlayfieldSizeY
                * GameVariables.BossBobY;

            //arrival: fly straight down from the spawn point above the
            //screen until the boss reaches its patrol line
            if (!bossPatrolActive)
            {
                float distanceY = centerY - boss.Position.Y;

                if (Math.Abs(distanceY) <= GameVariables.BossArrivalSnap)
                {
                    boss.Position = new Vector3(boss.Position.X, centerY,
                        0.0f);
                    boss.Velocity = Vector3.Zero;
                    bossPatrolActive = true;

                    //now that it is on screen, pick left or right at random
                    bossPatrolDirection = random.Next(2) == 0 ? -1.0f : 1.0f;

                    //a short beat before the first volley
                    boss.fireTimer = 1.0f;
                }
                else
                {
                    float stepY = MathHelper.Clamp(distanceY * 0.05f,
                        -GameVariables.BossArrivalSpeed,
                        GameVariables.BossArrivalSpeed);

                    boss.Velocity = new Vector3(0.0f, stepY, 0.0f);
                }

                return; //no guns until it is in position
            }

            //patrol straight left and right across the upper screen; once
            //it nears the map edge it turns around and heads the other way
            if (boss.Position.X >= sweepX)
            {
                bossPatrolDirection = -1.0f;
            }
            else if (boss.Position.X <= -sweepX)
            {
                bossPatrolDirection = 1.0f;
            }

            //a gentle vertical bob while it crosses
            float targetY = centerY + (float)Math.Sin(boss.PatternTime * 2.2f)
                * bobY;
            float yStep = MathHelper.Clamp((targetY - boss.Position.Y) * 0.06f,
                -8.0f, 8.0f);

            boss.Velocity = new Vector3(
                bossPatrolDirection * GameVariables.BossPatrolSpeed,
                yStep, 0.0f);

            //the boss keeps its heading: no rotation, just the horizontal run
            if (boss.Rotation != 0.0f)
            {
                boss.Rotation = 0.0f;
            }

            if (p.ship.IsActive && boss.fireTimer <= 0.0f)
            {
                FireBossVolley(boss);
                boss.fireTimer = 2.0f;
            }
        }

        ///<summary>
        ///Fires the UFO boss's volley: an eight-way ring, rotated a little on
        ///each shot so it is harder to read.
        ///</summary>
        private void FireBossVolley(EnemyShip boss)
        {
            float ringStep = MathHelper.TwoPi / 8.0f;

            for (int i = 0; i < 8; i++)
            {
                boss.ShootBulletInDirection(DirectionFromAngle(
                    i * ringStep + boss.PatternTime * 0.3f));
            }

            soundHandler.PlayCue("tx0_fire1");
        }

        ///<summary>Turns a model angle into a unit direction (nose down at 0).</summary>
        private static Vector3 DirectionFromAngle(float angle)
        {
            return new Vector3((float)Math.Sin(angle),
                -(float)Math.Cos(angle), 0.0f);
        }

        ///<summary>
        ///The world position an escort wants to hold: a flank slot built from
        ///the pilot's heading and the escort's flight pattern. Every slot
        ///stays beside the pilot (never behind) and at least
        ///<see cref="GameVariables.AllyMinDistance"/> away.
        ///</summary>
        private Vector3 AllyFormationTarget()
        {
            float lateral;
            float ahead;

            switch (escort.Ally.Pattern)
            {
                case AllyFlightPattern.WingLeft:
                    lateral = -1.0f;
                    ahead = 0.0f;
                    break;

                case AllyFlightPattern.WingRight:
                    lateral = 1.0f;
                    ahead = 0.0f;
                    break;

                case AllyFlightPattern.WeaveAhead:
                    //sweep along the starboard flank, drifting slightly ahead
                    lateral = 0.9f
                        + 0.3f * (float)Math.Sin(allyPatternTime * 1.6f);
                    ahead = 0.45f
                        + 0.15f * (float)Math.Cos(allyPatternTime * 1.6f);
                    break;

                case AllyFlightPattern.Orbit:
                    //circle on the starboard flank; the ahead term never goes
                    //negative, so the escort never swings behind the pilot
                    lateral = 1.1f
                        + 0.35f * (float)Math.Cos(allyPatternTime * 1.2f);
                    ahead = 0.4f
                        + 0.3f * (float)Math.Sin(allyPatternTime * 1.2f);
                    break;

                default:    //WingOuter
                    lateral = -1.25f;
                    ahead = 0.2f;
                    break;
            }

            //the pilot's nose and starboard wing, in world space
            Vector3 forward = new((float)Math.Sin(p.ship.Rotation),
                -(float)Math.Cos(p.ship.Rotation), 0.0f);
            Vector3 right = new((float)Math.Cos(p.ship.Rotation),
                (float)Math.Sin(p.ship.Rotation), 0.0f);

            float standoff = GameVariables.AllyStandoff;
            Vector3 offset = right * (lateral * standoff)
                + forward * (ahead * standoff);

            //never crowd the pilot: push the slot out to the minimum gap
            float minDistance = GameVariables.AllyMinDistance;

            if (offset.LengthSquared() < minDistance * minDistance)
            {
                if (offset.LengthSquared() > 0.0001f)
                {
                    offset.Normalize();
                }
                else
                {
                    offset = right;
                }

                offset *= minDistance;
            }

            return p.ship.Position + offset;
        }

        ///<summary>
        ///Picks the enemy this escort wants to shoot, following its own
        ///targeting habit and its own engagement range.
        ///</summary>
        private EnemyShip ChooseAllyTarget()
        {
            float rangeSq = escort.Ally.FireRange * escort.Ally.FireRange;
            bool farthest = escort.Ally.Targeting == AllyTargeting.Farthest;

            //"defend the pilot" sorts by distance to the pilot, the other
            //habits sort by distance to the escort itself
            Vector3 origin = (escort.Ally.Targeting
                == AllyTargeting.NearestToPlayer)
                ? p.ship.Position
                : allyShip.Position;

            EnemyShip bestTarget = null;
            float bestDistanceSq = farthest ? -1.0f : rangeSq;

            foreach (EnemyShip enemy in enemyShips)
            {
                if (!enemy.IsActive || enemy.IsAlly)
                {
                    continue;
                }

                float distanceSq = Vector3.DistanceSquared(origin,
                    enemy.Position);

                if (distanceSq > rangeSq)
                {
                    continue;
                }

                if (farthest ? distanceSq > bestDistanceSq
                    : distanceSq < bestDistanceSq)
                {
                    bestDistanceSq = distanceSq;
                    bestTarget = enemy;
                }
            }

            return bestTarget;
        }

        ///<summary>
        ///Projects a world position to screen pixels, so particle emitters
        ///land exactly on the object they belong to at any resolution or
        ///zoom level (the old 800x600-era screen math broke on other sizes).
        ///</summary>
        private Vector2 WorldToScreen(Vector3 worldPosition)
        {
            Vector3 screen = ScreenManager.GraphicsDevice.Viewport.Project(
                worldPosition, camera.Projection, camera.View, Matrix.Identity);

            return new Vector2(screen.X, screen.Y);
        }

        ///<summary>
        ///Emits the green jet exhaust: it burns at the tail of the ship, at
        ///a distance that scales with the ship model's own size (ships are
        ///different sizes), and stretches back along the thrust line like a
        ///jet engine flame.
        ///</summary>
        private void EmitExhaust(Player p)
        {
            //the ship on screen
            Vector2 shipScreen = WorldToScreen(p.ship.Position);

            //the tail of the ship in world space: the opposite end of the
            //nose (the nose is RotationMatrix.Backward, where bullets and
            //rockets exit)
            Vector3 worldTail = -p.ship.RotationMatrix.Backward;

            //the exhaust distance follows the ship model's bounding sphere,
            //so the plasma sits at the tail of every hull, not on top of it
            float tailDistance = p.ship.Model.Meshes[0].BoundingSphere.Radius
                * 1.15f;

            Vector2 tailTipScreen = WorldToScreen(
                p.ship.Position + worldTail * tailDistance);

            //the exhaust direction on screen, pointing away from the hull
            Vector2 tailDir = new(
                tailTipScreen.X - shipScreen.X,
                tailTipScreen.Y - shipScreen.Y);

            if (tailDir.LengthSquared() > 0.0001f)
            {
                tailDir.Normalize();
            }

            shipTrailX = tailTipScreen.X;
            shipTrailY = tailTipScreen.Y;

            //the plume stretches about one hull-length behind the tail and
            //scales with zoom, so it reads as a jet engine at any distance
            float plumeLength = Vector2.Distance(shipScreen, tailTipScreen)
                * 1.1f;
            float lateralSpread = plumeLength * 0.35f;

            particles.particlesCreate(shipTrail, shipTrailX, shipTrailY,
                2, 1, tailDir.X, tailDir.Y, plumeLength, lateralSpread); // Make the particles.
        }

        ///<summary>
        ///Fires a reaction-control jet near the head while rotating:
        ///pressing A burns the left-side jet, pressing D the right-side one.
        ///The flame always points away from the hull, pushing the nose into
        ///the turn — like real maneuvering thrusters in space.
        ///</summary>
        private void EmitRcsJet(Player p, int side)
        {
            //the nose of the ship in world space (same end the bullets exit)
            Vector3 worldNose = p.ship.RotationMatrix.Backward;

            //the lateral direction the nose swings towards when rotating
            Vector3 worldSide = new(
                +(float)Math.Cos(p.ship.Rotation),
                +(float)Math.Sin(p.ship.Rotation), 0.0f);

            float headDistance = p.ship.Model.Meshes[0].BoundingSphere.Radius
                * 1.05f;

            //the jet nozzle sits just off the head, on the flame's side
            Vector3 nozzle = p.ship.Position + worldNose * headDistance
                + worldSide * side * headDistance * 0.5f;

            //the flame pushes away from that side, into the turn
            Vector3 flameDir = worldSide * side;

            Vector2 nozzleScreen = WorldToScreen(nozzle);
            Vector2 flameTipScreen = WorldToScreen(
                nozzle + flameDir * headDistance);

            Vector2 plumeDir = new(
                flameTipScreen.X - nozzleScreen.X,
                flameTipScreen.Y - nozzleScreen.Y);

            if (plumeDir.LengthSquared() > 0.0001f)
            {
                plumeDir.Normalize();
            }

            //a shorter puff than the main engine: a thruster, not a burn
            float plumeLength = Vector2.Distance(
                WorldToScreen(p.ship.Position), nozzleScreen) * 0.8f;
            float lateralSpread = plumeLength * 0.35f;

            particles.particlesCreate(shipTrail, nozzleScreen.X, nozzleScreen.Y,
                2, 1, plumeDir.X, plumeDir.Y, plumeLength, lateralSpread);
        }

        private void EmitForwardThrusters(Player p)
        {
            EmitForwardThrusters(p.ship.Position, p.ship.RotationMatrix,
                p.ship.Model.Meshes[0].BoundingSphere.Radius);
        }

        ///<summary>
        ///Forward thrust: two bursts vent from the front of a ship, flanking
        ///the nose and pushing away from the hull — the reaction drives the
        ///ship along its travel direction, like twin nose thrusters.
        ///</summary>
        private void EmitForwardThrusters(Vector3 position,
            Matrix rotationMatrix, float hullRadius)
        {
            //the nose of the ship in world space (same end the bullets exit)
            Vector3 worldNose = rotationMatrix.Backward;

            //the lateral axis, for the twin nozzle offset
            Vector3 worldSide = new(
                rotationMatrix.Backward.Y,
                -rotationMatrix.Backward.X, 0.0f);

            float headDistance = hullRadius * 1.05f;

            //two nozzles flanking the centerline near the nose
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 nozzle = position + worldNose * headDistance
                    + worldSide * side * headDistance * 0.35f;

                //the flame vents forward, away from the hull
                Vector2 nozzleScreen = WorldToScreen(nozzle);
                Vector2 flameTipScreen = WorldToScreen(
                    nozzle + worldNose * headDistance);

                Vector2 plumeDir = new(
                    flameTipScreen.X - nozzleScreen.X,
                    flameTipScreen.Y - nozzleScreen.Y);

                if (plumeDir.LengthSquared() > 0.0001f)
                {
                    plumeDir.Normalize();
                }

                float plumeLength = Vector2.Distance(
                    WorldToScreen(position), nozzleScreen) * 0.85f;
                float lateralSpread = plumeLength * 0.3f;

                particles.particlesCreate(shipTrail, nozzleScreen.X,
                    nozzleScreen.Y, 2, 1, plumeDir.X, plumeDir.Y,
                    plumeLength, lateralSpread);
            }
        }

        private void zoomCamera(float newCameraHeight)
        {
            if (GameVariables._3D)
            {
                //the 3D camera's height lives on its (negative) Y axis
                float currentHeight = -camera.Position.Y * 3.0f;

                newCameraHeight = MathHelper.Clamp(
                    currentHeight + newCameraHeight,
                    GameVariables.MinZoomHeight, GameVariables.MaxZoomHeight)
                    - currentHeight;

                camera.SetTranslation(new Vector3(0.0f, -newCameraHeight / 3,
                    newCameraHeight / 1000));
            }
            else
            {
                //clamp the camera height so fully zoomed views stay sane
                newCameraHeight = MathHelper.Clamp(
                    camera.Position.Z + newCameraHeight,
                    GameVariables.MinZoomHeight, GameVariables.MaxZoomHeight)
                    - camera.Position.Z;

                camera.SetTranslation(new Vector3(0.0f, 0.0f, newCameraHeight));
            }
        }

        ///<summary>
        ///Spawns small asteroids at the given world position (used when a
        ///large asteroid is destroyed and splits in two).
        ///</summary>
        private void SpawnSplitAsteroids(Vector3 position, int count)
        {
            for (int n = 0; n < count; n++)
            {
                //the split-only slots live after the base small asteroids
                for (int i = GameVariables.NumAsteroids2; i < asteroid2List.Length; i++)
                {
                    if (!asteroid2List[i].isActive)
                    {
                        double angle = random.NextDouble() * 2 * Math.PI;

                        asteroid2List[i].position = position;
                        asteroid2List[i].direction.X = -(float)Math.Sin(angle);
                        asteroid2List[i].direction.Y = (float)Math.Cos(angle);
                        asteroid2List[i].speed = GameVariables.AsteroidMinSpeed +
                           (float)random.NextDouble() * GameVariables.AsteroidMaxSpeed +
                           asteroidSpeed;

                        //wave levels let the fragments drift down and off the
                        //bottom, so a split large asteroid still clears
                        if (IsRaptorLevel)
                        {
                            float fall = (float)(random.NextDouble() * 0.5 - 0.25);

                            asteroid2List[i].direction = new Vector3(
                                (float)Math.Sin(fall),
                                -(float)Math.Cos(fall), 0.0f);
                            asteroid2List[i].speed =
                                GameVariables.WaveAsteroidMinSpeed
                                + (float)random.NextDouble()
                                    * GameVariables.WaveAsteroidMaxSpeed;
                        }

                        asteroid2List[i].isActive = true;
                        asteroid2List[i].isWave = IsRaptorLevel;
                        break;
                    }
                }
            }
        }

        ///<summary>
        ///Rockets and atom bombs trickle back over time up to the escort's
        ///loadout, so the pilot always has ordnance again eventually.
        ///</summary>
        private void RefillAmmo(float delta)
        {
            if (!p.ship.IsActive || p.lives <= 0)
            {
                return;
            }

            if (p.Rockets < escort.Rockets)
            {
                rocketRefillTimer += delta;

                if (rocketRefillTimer >= GameVariables.RocketRefillSeconds)
                {
                    rocketRefillTimer -= GameVariables.RocketRefillSeconds;
                    p.Rockets = Math.Min(escort.Rockets, p.Rockets + 1);
                }
            }
            else
            {
                rocketRefillTimer = 0.0f;
            }

            if (p.AtomBombs < escort.AtomBombs)
            {
                atomRefillTimer += delta;

                if (atomRefillTimer >= GameVariables.AtomBombRefillSeconds)
                {
                    atomRefillTimer -= GameVariables.AtomBombRefillSeconds;
                    p.AtomBombs = Math.Min(escort.AtomBombs, p.AtomBombs + 1);
                }
            }
            else
            {
                atomRefillTimer = 0.0f;
            }
        }

        ///<summary>
        ///Steers every active rocket towards the nearest active target — an
        ///enemy ship (wave ships and the boss included) or an asteroid —
        ///so rockets home in on whichever is closest.
        ///</summary>
        private void HomeRockets(GameTime gameTime)
        {
            float delta = (float)gameTime.ElapsedGameTime.TotalSeconds;

            for (int j = 0; j < p.rocketList.Length; j++)
            {
                if (!p.rocketList[j].IsActive)
                {
                    continue;
                }

                float bestDistanceSq = float.MaxValue;
                Vector3 bestTarget = Vector3.Zero;
                bool targetFound = false;

                for (int i = 0; i < asteroid1List.Length; i++)
                {
                    if (!asteroid1List[i].isActive)
                    {
                        continue;
                    }

                    float distanceSq = Vector3.DistanceSquared(
                        p.rocketList[j].position, asteroid1List[i].position);

                    if (distanceSq < bestDistanceSq)
                    {
                        bestDistanceSq = distanceSq;
                        bestTarget = asteroid1List[i].position;
                        targetFound = true;
                    }
                }

                for (int i = 0; i < asteroid2List.Length; i++)
                {
                    if (!asteroid2List[i].isActive)
                    {
                        continue;
                    }

                    float distanceSq = Vector3.DistanceSquared(
                        p.rocketList[j].position, asteroid2List[i].position);

                    if (distanceSq < bestDistanceSq)
                    {
                        bestDistanceSq = distanceSq;
                        bestTarget = asteroid2List[i].position;
                        targetFound = true;
                    }
                }

                //enemy ships compete with the asteroids for the rocket's
                //attention, so whichever is closest gets tracked
                foreach (EnemyShip enemy in enemyShips)
                {
                    if (!enemy.IsActive)
                    {
                        continue;
                    }

                    float distanceSq = Vector3.DistanceSquared(
                        p.rocketList[j].position, enemy.Position);

                    if (distanceSq < bestDistanceSq)
                    {
                        bestDistanceSq = distanceSq;
                        bestTarget = enemy.Position;
                        targetFound = true;
                    }
                }

                if (targetFound)
                {
                    p.rocketList[j].SteerToward(bestTarget, 3.0f, delta);
                }
            }
        }

        #endregion

        #region Input Handling

        private new bool IsActive
        {
            get
            {
                // Pause behavior.
                return base.IsActive;
            }
        }

        ///<summary>
        ///Level 2+ movement: W/A/S/D strafe up/left/down/right with no
        ///rotation, and the hull keeps facing the top of the screen. The
        ///exhaust and reaction jets reuse the level 1 effects.
        ///</summary>
        private void HandleRaptorMovement(InputState input)
        {
            bool up = p.ship.IsActive
                && input.IsNewKeyStillPress(Keys.W, PlayerIndex.One);
            bool down = p.ship.IsActive
                && input.IsNewKeyStillPress(Keys.S, PlayerIndex.One);
            bool left = p.ship.IsActive
                && input.IsNewKeyStillPress(Keys.A, PlayerIndex.One);
            bool right = p.ship.IsActive
                && input.IsNewKeyStillPress(Keys.D, PlayerIndex.One);

            if (!up && !down && !left && !right)
            {
                soundHandler.PauseMyEngineSound();
                return;
            }

            Vector3 strafe = new(
                (right ? 1.0f : 0.0f) - (left ? 1.0f : 0.0f),
                (up ? 1.0f : 0.0f) - (down ? 1.0f : 0.0f),
                0.0f);

            //normalize so diagonals are not faster than the cardinals
            if (strafe.LengthSquared() > 0.0f)
            {
                strafe.Normalize();
            }

            p.ship.Update(strafe * GameVariables.RaptorThrust
                * escort.ThrustScale);

            soundHandler.PlayMyEngineSound();

            if (up)
            {
                EmitExhaust(p);
            }

            if (down)
            {
                EmitForwardThrusters(p);
            }

            if (left)
            {
                EmitRcsJet(p, -1);
            }

            if (right)
            {
                EmitRcsJet(p, +1);
            }
        }

        ///<summary>
        ///Lets the game respond to p input. Unlike the Update method,
        ///this will only be called when the gameplay screen is active.
        ///</summary>
        public override void HandleInput(InputState input)
        {
            if (input == null)
            {
                throw new ArgumentNullException("input");
            }

            if (input.PauseGame)
            {
                soundHandler.PauseMusic();

                if (p.lives == 0)
                {
                    LoadingScreen.Load(ScreenManager, true, new BackgroundScreen(),
                        new MainMenuScreen());
                }
                else
                {
                    //If they pressed pause, bring up the pause menu screen.
                    ScreenManager.AddScreen(new PauseMenuScreen(null));
                }
            }
            else
            {
                soundHandler.ResumeMusic();

                //did we activated the atom bomb?
                if (p.ship.IsActive && (input.IsNewKeyPress(Keys.B)
                    || input.IsMouseMiddleButtonPressed())
                    && (p.AtomBombs > 0))
                {
                    for (int i = 0; i < asteroid2List.Length; i++)
                    {
                        if (i < asteroid1List.Length)
                        {
                            if (asteroid1List[i].isActive)
                            {
                                asteroid1List[i].isActive = false;
                            }
                        }

                        if (asteroid2List[i].isActive)
                        {
                            asteroid2List[i].isActive = false;
                        }
                    }

                    activeAsteroids = 0;
                    p.AtomBombs -= 1;

                    //the blast takes the enemy ships with it; the boss is
                    //too big and shrugs it off
                    foreach (EnemyShip enemy in enemyShips)
                    {
                        if (enemy.IsActive && !enemy.IsAlly && !enemy.IsBoss)
                        {
                            enemy.IsActive = false;
                            p.Score += GameVariables.EnemyShipBonus;

                            Vector2 enemyBombScreen = WorldToScreen(
                                enemy.Position);
                            particles.particlesCreate(explosion,
                                enemyBombScreen.X, enemyBombScreen.Y,
                                random.Next(12, 16), 2);
                        }
                    }

                    //the bomb detonates at the world origin (screen centre)
                    Vector2 bombScreen = WorldToScreen(Vector3.Zero);
                    explosionX = bombScreen.X;
                    explosionY = bombScreen.Y;

                    particles.particlesCreate(explosion, explosionX, explosionY,
                        random.Next(50, 75), 2); // Make the particles.*/

                    // Make a sound when we fire.
                    soundHandler.PlayCue("explosion3");
                }

                particles.particlesUpdate(explosion, 2);

                //are we shooting bullets? the trigger can be held: the shot
                //rate is the escort's fire interval (the Gunner fires twice
                //as fast)
                if (p.ship.IsActive && bulletCooldownTimer <= 0.0f
                    && (input.IsNewKeyPress(Keys.Space)
                        || input.IsNewKeyStillPress(Keys.Space,
                            PlayerIndex.One)
                        || input.IsMouseLeftButtonStillPressed()))
                {
                    if (p.ShootBullet())
                    {
                        bulletCooldownTimer = escort.FireInterval;

                        // Make a sound when we fire.
                        soundHandler.PlayCue("tx0_fire1");
                    }
                }

                //are we shooting rockets?
                if (p.ship.IsActive && (input.IsNewKeyPress(Keys.R)
                    || input.IsMouseRightButtonPressed()))
                {
                    if (p.ShootRocket())
                    {
                        // Make a sound when we fire.
                        soundHandler.PlayCue("hax2_fire");
                    }
                }

                if (IsRaptorLevel)
                {
                    //level 2+ is a fixed-screen shooter: WASD strafes, the
                    //hull keeps facing up and the waves come from above
                    HandleRaptorMovement(input);
                }
                else
                {
                    //Rotate to the viewer left while the A key is down
                    if (p.ship.IsActive && input.IsNewKeyStillPress(Keys.A,
                        PlayerIndex.One))
                    {
                        p.ship.Rotation += 0.10f;
                        soundHandler.PlayMyEngineSound();

                        //reaction-control jet on the left side of the head
                        EmitRcsJet(p, -1);
                    }

                    //Rotate to the viewer right while the D key is down
                    if (p.ship.IsActive && input.IsNewKeyStillPress(Keys.D,
                        PlayerIndex.One))
                    {
                        p.ship.Rotation -= 0.10f;
                        soundHandler.PlayMyEngineSound();

                        //reaction-control jet on the right side of the head
                        EmitRcsJet(p, +1);
                    }

                    //Move Up while the W key is pressed: thrust along the
                    //nose (the same forward direction the bullets leave)
                    if (p.ship.IsActive && input.IsNewKeyStillPress(Keys.W,
                        PlayerIndex.One))
                    {
                        //Create some velocity if the Up key is down.
                        Vector3 modelVelocityAdd = Vector3.Zero;

                        //the nose points along (sin, -cos) at rotation 0
                        modelVelocityAdd.X = +(float)Math.Sin(p.ship.Rotation);
                        modelVelocityAdd.Y = -(float)Math.Cos(p.ship.Rotation);

                        //Now scale our direction by pressing this key, with the
                        //escort's thrust bonus (the Scout is 25% faster)
                        modelVelocityAdd *= 6 * escort.ThrustScale;

                        //Finally, add this vector to our velocity.
                        p.ship.Update(modelVelocityAdd);

                        soundHandler.PlayMyEngineSound();

                        //green plasma back push
                        EmitExhaust(p);
                    }

                    //Move Down while the S key is pressed: brake and thrust
                    //backwards out of the nose thrusters
                    if (p.ship.IsActive && input.IsNewKeyStillPress(Keys.S,
                        PlayerIndex.One))
                    {
                        //Create some velocity if the Down key is down.
                        Vector3 modelVelocityAdd = Vector3.Zero;

                        //opposite of the nose direction
                        modelVelocityAdd.X = -(float)Math.Sin(p.ship.Rotation);
                        modelVelocityAdd.Y = +(float)Math.Cos(p.ship.Rotation);

                        //Now scale our direction by pressing this key, with the
                        //escort's thrust bonus (the Scout is 25% faster)
                        modelVelocityAdd *= 6 * escort.ThrustScale;

                        //Finally, add this vector to our velocity.
                        p.ship.Update(modelVelocityAdd);

                        soundHandler.PlayMyEngineSound();

                        //twin thrusters venting from the front of the ship
                        EmitForwardThrusters(p);
                    }

                    if (p.ship.IsActive
                        && !input.IsNewKeyStillPress(Keys.W, PlayerIndex.One)
                        && !input.IsNewKeyStillPress(Keys.S, PlayerIndex.One)
                        && !input.IsNewKeyStillPress(Keys.A, PlayerIndex.One)
                        && !input.IsNewKeyStillPress(Keys.D, PlayerIndex.One))
                    {
                        soundHandler.PauseMyEngineSound();
                    }
                }

                particles.particlesUpdate(shipTrail, 1);

                if (input.IsNewKeyPress(Keys.F1))
                {
                    camera.Position = new Vector3(0.0f, 0.0f, GameVariables.CameraHeight);

                    GameVariables._3D = false;
                }

                if (input.IsNewKeyPress(Keys.F2))
                {
                    camera.Position = new Vector3(0.0f, -GameVariables.CameraHeight / 3,
                        GameVariables.CameraHeight / 10000);

                    GameVariables._3D = true;
                }

                //ZOOM IN if E key is pressed
                if (input.IsNewKeyStillPress(Keys.E, PlayerIndex.One))
                {
                    //clamp the playfield so it can never collapse to zero
                    GameVariables.PlayfieldSizeX = MathHelper.Clamp(
                        GameVariables.PlayfieldSizeX - 200,
                        GameVariables.MinPlayfieldSize,
                        GameVariables.MaxPlayfieldSize);
                    GameVariables.PlayfieldSizeY = MathHelper.Clamp(
                        GameVariables.PlayfieldSizeY - 200,
                        GameVariables.MinPlayfieldSize,
                        GameVariables.MaxPlayfieldSize);

                    zoomCamera(-500);
                }

                //ZOOM OUT if Q key is pressed
                if (input.IsNewKeyStillPress(Keys.Q, PlayerIndex.One))
                {
                    GameVariables.PlayfieldSizeX = MathHelper.Clamp(
                        GameVariables.PlayfieldSizeX + 200,
                        GameVariables.MinPlayfieldSize,
                        GameVariables.MaxPlayfieldSize);
                    GameVariables.PlayfieldSizeY = MathHelper.Clamp(
                        GameVariables.PlayfieldSizeY + 200,
                        GameVariables.MinPlayfieldSize,
                        GameVariables.MaxPlayfieldSize);

                    zoomCamera(+500);
                }
            }
        }

        #endregion

        #region Update and Draw

        //<summary>
        //Updates the state of the game.
        //</summary>
        public override void Update(GameTime gameTime, bool otherScreenHasFocus,
                                                      bool coveredByOtherScreen)
        {
            if (IsActive)
            {
                HomeRockets(gameTime);

                //rockets and atom bombs trickle back over time
                RefillAmmo((float)gameTime.ElapsedGameTime.TotalSeconds);

                //recharge the held-trigger fire cooldown
                bulletCooldownTimer -= (float)gameTime.ElapsedGameTime.TotalSeconds;

                if (bulletCooldownTimer < 0.0f)
                {
                    bulletCooldownTimer = 0.0f;
                }

                //steer the red enemies and the ally, then simulate them
                SteerShips(gameTime);

                p.Update(gameTime);

                if (IsRaptorLevel)
                {
                    ClampRaptorPlayer();
                }

                foreach (EnemyShip enemy in enemyShips)
                {
                    if (enemy.IsActive)
                    {
                        enemy.Update(gameTime);

                        //a wave ship that dives past the bottom is gone;
                        //this is what lets a wave clear even if the pilot
                        //dodges it instead of shooting it down
                        if (enemy.IsWaveEnemy
                            && enemy.Position.Y < -GameVariables.PlayfieldSizeY)
                        {
                            enemy.IsActive = false;
                        }
                    }
                }

                if (allyShip.IsActive)
                {
                    allyShip.Update(gameTime);
                }

                //a destroyed enemy returns after a short delay, as long
                //as the squadron is below its quota; wave levels instead
                //pace their ships through the WaveDirector
                if (IsRaptorLevel)
                {
                    enemyRespawnTimer = 0.0f;
                }
                else if (enemyRespawnTimer >= GameVariables.EnemySpawnSeconds)
                {
                    enemyRespawnTimer = 0.0f;

                    int activeEnemies = CountActiveEnemies();

                    if (activeEnemies < GameVariables.NumEnemyShips)
                    {
                        SpawnEnemyShip();
                    }
                }
                else
                {
                    enemyRespawnTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;
                }

                //the ally returns a few seconds after it falls, as long
                //as the player is still flying
                if (!allyShip.IsActive && p.ship.IsActive && p.lives > 0)
                {
                    allyRespawnTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;

                    if (allyRespawnTimer >= 3.0f)
                    {
                        SpawnAllyShip();

                        //Make a sound when we warp.
                        soundHandler.PlayCue("hyperspace_activate");
                    }
                }

                //auto respawn: when the ship is destroyed but lives remain,
                //warp back into the fight after a short pause
                if (!p.ship.IsActive && p.lives > 0)
                {
                    respawnTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;

                    if (respawnTimer >= 1.0f)
                    {
                        respawnTimer = 0.0f;
                        p.WarpToCenter();

                        //level 2+ keeps the pilot facing the incoming waves
                        if (IsRaptorLevel)
                        {
                            p.ship.Rotation = MathHelper.Pi;
                            p.ship.WrapEdges = false;
                            p.ship.Position = new Vector3(0.0f,
                                GameVariables.PlayfieldSizeY
                                    * GameVariables.RaptorStartY,
                                0.0f);
                        }

                        //Make a sound when we warp.
                        soundHandler.PlayCue("hyperspace_activate");
                    }
                }

                //Play gameOver if we are 100% dead
                if (p.lives == 0)
                {
                    soundHandler.PlayGameOver();

                    //return to the main menu automatically after a short pause
                    gameOverTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;

                    if (gameOverTimer >= 4.0f && !returnedToMenu)
                    {
                        returnedToMenu = true;
                        LoadingScreen.Load(ScreenManager, true, new BackgroundScreen(),
                            new MainMenuScreen());
                    }
                }

                if (UseScrollingBackground)
                {
                    myBackground.Update(gameTime);
                    UpdateWaveDirector((float)gameTime.ElapsedGameTime.TotalSeconds);
                }

                for (int i = 0; i < asteroid2List.Length; i++)
                {
                    bool wasActive = false;

                    if (i < GameVariables.NumAsteroids1)
                    {
                        wasActive = asteroid1List[i].isActive;
                        asteroid1List[i].Update((float)gameTime.ElapsedGameTime.TotalSeconds);

                        if (wasActive && !asteroid1List[i].isActive
                            && activeAsteroids > 0)
                        {
                            //a wave asteroid left through the bottom
                            activeAsteroids -= 1;
                        }
                    }

                    wasActive = asteroid2List[i].isActive;
                    asteroid2List[i].Update((float)gameTime.ElapsedGameTime.TotalSeconds);

                    if (wasActive && !asteroid2List[i].isActive
                        && activeAsteroids > 0)
                    {
                        activeAsteroids -= 1;
                    }
                }

                if ((collisionsHandler.CheckForBulletAsteroidCollision(
                    bulletModel.Meshes[0].BoundingSphere.Radius,
                    asteroidModels[0].Meshes[0].BoundingSphere.Radius,
                    p, asteroid1List)))
                {
                    //large asteroids are too tough for a bullet: they split in two
                    SpawnSplitAsteroids(new Vector3(
                        collisionsHandler.explosionPosition.X,
                        collisionsHandler.explosionPosition.Y, 0.0f),
                        GameVariables.AsteroidSplitCount);
                    activeAsteroids += 1;

                    //the emitter sits on the explosion, on screen
                    Vector2 explosionScreen = WorldToScreen(new Vector3(
                        collisionsHandler.explosionPosition.X,
                        collisionsHandler.explosionPosition.Y, 0.0f));
                    explosionX = explosionScreen.X;
                    explosionY = explosionScreen.Y;

                    particles.particlesCreate(explosion, explosionX, explosionY,
                        random.Next(5, 8), 2);

                    //a large asteroid breaks into smaller ones
                    soundHandler.PlayCue("explosion4");
                }
                else if (collisionsHandler.CheckForBulletAsteroidCollision(
                    bulletModel.Meshes[0].BoundingSphere.Radius,
                    asteroidModels[1].Meshes[0].BoundingSphere.Radius,
                    p, asteroid2List))
                {
                    activeAsteroids -= 1;

                    //the emitter sits on the explosion, on screen
                    Vector2 explosionScreen = WorldToScreen(new Vector3(
                        collisionsHandler.explosionPosition.X,
                        collisionsHandler.explosionPosition.Y, 0.0f));
                    explosionX = explosionScreen.X;
                    explosionY = explosionScreen.Y;

                    particles.particlesCreate(explosion, explosionX, explosionY,
                        random.Next(5, 8), 2);

                    //a small asteroid is destroyed
                    soundHandler.PlayCue("explosion1");
                }

                int rocketHit = collisionsHandler.CheckForRocketAsteroidCollision(
                    rocketModel.Meshes[0].BoundingSphere.Radius,
                    asteroidModels[0].Meshes[0].BoundingSphere.Radius,
                    asteroidModels[1].Meshes[0].BoundingSphere.Radius,
                    p, asteroid1List, asteroid2List);

                if (rocketHit != 0)
                {
                    if (rocketHit == 2)
                    {
                        //large asteroids are too tough for a rocket: they split in two
                        SpawnSplitAsteroids(new Vector3(
                            collisionsHandler.explosionPosition.X,
                            collisionsHandler.explosionPosition.Y, 0.0f),
                            GameVariables.AsteroidSplitCount);
                        activeAsteroids += 1;
                    }
                    else
                    {
                        activeAsteroids -= 1;
                    }

                    //the emitter sits on the explosion, on screen
                    Vector2 rocketExplosionScreen = WorldToScreen(new Vector3(
                        collisionsHandler.explosionPosition.X,
                        collisionsHandler.explosionPosition.Y, 0.0f));
                    explosionX = rocketExplosionScreen.X;
                    explosionY = rocketExplosionScreen.Y;

                    particles.particlesCreate(explosion, explosionX, explosionY,
                        random.Next(10, 15), 2);

                    if (rocketHit == 2)
                    {
                        //the large asteroid broke into smaller ones
                        soundHandler.PlayCue("explosion4");
                    }
                    else
                    {
                        //the small asteroid was destroyed
                        soundHandler.PlayCue("explosion1");
                    }
                }

                //player and ally fire against the enemy / ally ships
                foreach (EnemyShip enemy in enemyShips)
                {
                    if (!enemy.IsActive || enemy.IsAlly)
                    {
                        continue;
                    }

                    if (collisionsHandler.CheckForBulletEnemyShip(
                        bulletModel.Meshes[0].BoundingSphere.Radius,
                        p, enemy)
                        && !enemy.IsActive)
                    {
                        //the shot destroyed the enemy
                        Vector2 enemyExplosionScreen = WorldToScreen(new Vector3(
                            collisionsHandler.explosionPosition.X,
                            collisionsHandler.explosionPosition.Y, 0.0f));
                        int burst = enemy.IsBoss
                            ? random.Next(24, 32)
                            : random.Next(10, 15);

                        particles.particlesCreate(explosion,
                            enemyExplosionScreen.X, enemyExplosionScreen.Y,
                            burst, 2);

                        //a enemy ship was destroyed
                        soundHandler.PlayCue(enemy.IsBoss
                            ? "explosion4"
                            : "explosion2");
                    }

                    if (collisionsHandler.CheckForRocketEnemyShip(
                        rocketModel.Meshes[0].BoundingSphere.Radius,
                        p, enemy))
                    {
                        //the rocket destroyed the enemy outright (or hit
                        //the boss for heavy shield damage)
                        Vector2 enemyRocketScreen = WorldToScreen(new Vector3(
                            collisionsHandler.explosionPosition.X,
                            collisionsHandler.explosionPosition.Y, 0.0f));
                        int rocketBurst = enemy.IsBoss
                            ? random.Next(24, 32)
                            : random.Next(10, 15);

                        particles.particlesCreate(explosion,
                            enemyRocketScreen.X, enemyRocketScreen.Y,
                            rocketBurst, 2);

                        soundHandler.PlayCue(enemy.IsBoss
                            ? "explosion4"
                            : "explosion2");
                    }
                }

                //the ally's guns count for the player's score
                foreach (EnemyShip enemy in enemyShips)
                {
                    if (!enemy.IsActive || enemy.IsAlly)
                    {
                        continue;
                    }

                    if (collisionsHandler.CheckForAllyBulletEnemyShip(
                        bulletModel.Meshes[0].BoundingSphere.Radius,
                        allyShip, enemy)
                        && !enemy.IsActive)
                    {
                        //the ally shot destroyed the enemy: credit the player
                        p.Score += enemy.IsBoss
                            ? GameVariables.BossBonus
                            : GameVariables.EnemyShipBonus;

                        Vector2 allyKillScreen = WorldToScreen(new Vector3(
                            collisionsHandler.explosionPosition.X,
                            collisionsHandler.explosionPosition.Y, 0.0f));
                        int allyBurst = enemy.IsBoss
                            ? random.Next(24, 32)
                            : random.Next(10, 15);

                        particles.particlesCreate(explosion,
                            allyKillScreen.X, allyKillScreen.Y,
                            allyBurst, 2);

                        soundHandler.PlayCue(enemy.IsBoss
                            ? "explosion4"
                            : "explosion2");
                    }
                }

                //enemy fire against the player and the ally
                foreach (EnemyShip enemy in enemyShips)
                {
                    if (!enemy.IsActive || enemy.IsAlly)
                    {
                        continue;
                    }

                    if (collisionsHandler.CheckForEnemyBulletShip(
                        bulletModel.Meshes[0].BoundingSphere.Radius,
                        p, enemy))
                    {
                        if (!p.ship.IsActive)
                        {
                            //the player's ship was destroyed
                            Vector2 shipHitScreen = WorldToScreen(new Vector3(
                                collisionsHandler.explosionPosition.X,
                                collisionsHandler.explosionPosition.Y, 0.0f));
                            particles.particlesCreate(explosion,
                                shipHitScreen.X, shipHitScreen.Y,
                                random.Next(16, 18), 2);

                            soundHandler.PlayCue("explosion2");
                        }
                        else
                        {
                            //a meteor-class shield hit
                            soundHandler.PlayCue("phase_collide_ship1");
                        }
                    }

                    if (allyShip.IsActive
                        && collisionsHandler.CheckForEnemyBulletAlly(
                            bulletModel.Meshes[0].BoundingSphere.Radius,
                            allyShip, enemy)
                        && !allyShip.IsActive)
                    {
                        //the ally escort went down
                        Vector2 allyHitScreen = WorldToScreen(new Vector3(
                            collisionsHandler.explosionPosition.X,
                            collisionsHandler.explosionPosition.Y, 0.0f));
                        particles.particlesCreate(explosion,
                            allyHitScreen.X, allyHitScreen.Y,
                            random.Next(12, 16), 2);

                        soundHandler.PlayCue("explosion2");
                    }
                }

                //hull-vs-hull shield collisions: while both shields hold the
                //ships bounce apart and drain; when one shield gives in,
                //that ship blows up
                foreach (EnemyShip enemy in enemyShips)
                {
                    if (!enemy.IsActive || enemy.IsAlly)
                    {
                        continue;
                    }

                    if (p.ship.IsActive
                        && collisionsHandler.CheckForPlayerEnemyShipCollision(
                            p, enemy))
                    {
                        if (p.ship.IsActive && enemy.IsActive)
                        {
                            //both shields held: bounce with a clang
                            soundHandler.PlayCue("shield_collide_ship1");
                        }
                        else
                        {
                            //at least one ship blew up
                            Vector2 ramScreen = WorldToScreen(new Vector3(
                                collisionsHandler.explosionPosition.X,
                                collisionsHandler.explosionPosition.Y, 0.0f));
                            particles.particlesCreate(explosion,
                                ramScreen.X, ramScreen.Y,
                                random.Next(14, 18), 2);

                            soundHandler.PlayCue("explosion2");
                        }
                    }

                    if (allyShip.IsActive
                        && collisionsHandler.CheckForAllyEnemyShipCollision(
                            allyShip, enemy, out bool allyDestroyed,
                            out bool enemyDestroyed))
                    {
                        if (allyDestroyed || enemyDestroyed)
                        {
                            Vector2 allyRamScreen = WorldToScreen(new Vector3(
                                collisionsHandler.explosionPosition.X,
                                collisionsHandler.explosionPosition.Y, 0.0f));
                            particles.particlesCreate(explosion,
                                allyRamScreen.X, allyRamScreen.Y,
                                random.Next(12, 16), 2);

                            if (enemyDestroyed)
                            {
                                //the ally rammed an enemy down: credit the player
                                p.Score += enemy.IsBoss
                                    ? GameVariables.BossBonus
                                    : GameVariables.EnemyShipBonus;
                            }

                            soundHandler.PlayCue("explosion2");
                        }
                        else
                        {
                            soundHandler.PlayCue("shield_collide_ship1");
                        }
                    }
                }

                particles.particlesUpdate(explosion, 2);

                //recalculate the ship radius
                shipRadius(p, 80);

                if (collisionsHandler.CheckForShipAsteroidCollision(
                    asteroidModels[0].Meshes[0].BoundingSphere.Radius,
                    asteroidModels[1].Meshes[0].BoundingSphere.Radius,
                    asteroid1List, asteroid2List, p))
                {
                    activeAsteroids -= 1;

                    if (p.Shield < 0)
                    {
                        //the emitter sits on the destroyed ship, on screen
                        Vector2 shipExplosionScreen = WorldToScreen(
                            p.ship.Position);
                        explosionX = shipExplosionScreen.X;
                        explosionY = shipExplosionScreen.Y;

                        particles.particlesCreate(explosion, explosionX, explosionY,
                            random.Next(16, 18), 2);

                        //the ship and the asteroid are both destroyed
                        soundHandler.PlayCue("explosion2");
                    }
                    else
                    {
                        soundHandler.PlayCue("phase_collide_ship1");
                    }
                }

                particles.particlesUpdate(explosion, 2);

                collisionsHandler.CheckForAsteroidCollision(
                    asteroidModels[0].Meshes[0].BoundingSphere.Radius, asteroid1List,
                    asteroidModels[1].Meshes[0].BoundingSphere.Radius, asteroid2List);

                //level 1 clears the field to advance; level 2+ is closed by
                //the wave director once the starfield has played out
                if (!IsRaptorLevel && activeAsteroids == 0)
                {
                    activeAsteroids = GameVariables.NumAsteroids1 +
                        GameVariables.NumAsteroids2;
                    asteroidSpeed += GameVariables.AsteroidSpeedIncrement;
                    ResetAsteroids();
                }
            }

            camera.Update();

            base.Update(gameTime, otherScreenHasFocus, coveredByOtherScreen);
        }

        #region Draw, Draw Player, Draw Shooting and Draw Model

        public override void Draw(GameTime gameTime)
        {
            Vector2 titlePosition = new(400, 300);
            Vector2 titleOrigin = font.MeasureString(Resources.GameOver) / 2;
            Color titleColor = new((byte)139, (byte)0, (byte)0, TransitionAlpha);

            float titleScale = 2.0f;

            ScreenManager.GraphicsDevice.Clear(Color.CornflowerBlue);

            if (UseScrollingBackground)
            {
                //the starfield samples with linear wrapping; the level flies
                //it from start to end once, so it stops at the last frame
                spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque,
                    SamplerState.LinearWrap);
                myBackground.Draw(spriteBatch);
                spriteBatch.End();
            }
            else
            {
                spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque);

                Viewport viewport = ScreenManager.GraphicsDevice.Viewport;

                //stretch the background over the whole screen, with a gentle
                //parallax shift that follows the ship
                float fx = (p.ship.Position.X + GameVariables.PlayfieldSizeX) /
                    (2 * GameVariables.PlayfieldSizeX);
                float fy = (p.ship.Position.Y + GameVariables.PlayfieldSizeY) /
                    (2 * GameVariables.PlayfieldSizeY);
                float marginX = viewport.Width * 0.05f;
                float marginY = viewport.Height * 0.05f;

                Rectangle destination = new(
                    (int)(marginX * (fx - 0.5f)) - (int)marginX,
                    (int)(marginY * (fy - 0.5f)) - (int)marginY,
                    (int)(viewport.Width + 2 * marginX),
                    (int)(viewport.Height + 2 * marginY));

                Texture2D background = levelBackground ?? spaceBackgrounds[0];

                spriteBatch.Draw(background, destination, Color.White);

                spriteBatch.End();
            }

            for (int i = 0; i < asteroid2List.Length; i++)
            {
                Matrix asteroidTransform;

                if (i < GameVariables.NumAsteroids1)
                {
                    asteroidTransform = Matrix.CreateTranslation(asteroid1List[i].position);
                    if (asteroid1List[i].isActive)
                    {
                        DrawModel(asteroidModels[0], asteroidTransform, asteroid1Transforms);
                    }
                }

                asteroidTransform = Matrix.CreateTranslation(asteroid2List[i].position);
                if (asteroid2List[i].isActive)
                {
                    DrawModel(asteroidModels[1], asteroidTransform, asteroid2Transforms);
                }
            }

            DrawShooting(p);
            DrawPlayer(p);

            //enemy ships and their bullets
            foreach (EnemyShip enemy in enemyShips)
            {
                if (enemy.IsActive)
                {
                    spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque);

                    Matrix enemyTransform = Matrix.CreateScale(enemy.Scale)
                        * enemy.RotationMatrix
                        * Matrix.CreateTranslation(enemy.Position);
                    DrawModel(enemy.Model, enemyTransform, enemy.Transforms);

                    for (int i = 0; i < enemy.bulletList.Length; i++)
                    {
                        if (enemy.bulletList[i].IsActive)
                        {
                            Matrix bulletTransform = Matrix.CreateTranslation(
                                enemy.bulletList[i].position);
                            DrawModel(bulletModel, bulletTransform,
                                bulletTransforms);
                        }
                    }

                    spriteBatch.End();
                }
            }

            //the ally escort
            if (allyShip.IsActive)
            {
                spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque);

                Matrix allyTransform = allyShip.RotationMatrix
                    * Matrix.CreateTranslation(allyShip.Position);
                DrawModel(allyShip.Model, allyTransform, allyShip.Transforms);

                for (int i = 0; i < GameVariables.NumBullets; i++)
                {
                    if (allyShip.bulletList[i].IsActive)
                    {
                        Matrix bulletTransform = Matrix.CreateTranslation(
                            allyShip.bulletList[i].position);
                        DrawModel(bulletModel, bulletTransform,
                            bulletTransforms);
                    }
                }

                spriteBatch.End();
            }

            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend);

            spriteBatch.DrawString(lucidaConsole, "Score: " + p.Score, scorePosition, Color.LightGreen);
            spriteBatch.DrawString(lucidaConsole, "Level: " + GameVariables.CurrentLevel, levelPosition, Color.LightGreen);
            spriteBatch.DrawString(lucidaConsole, "Lives: " + p.lives, remainingLivesPosition, Color.LightGreen);
            spriteBatch.DrawString(lucidaConsole, "Asteroids: " + activeAsteroids, remainingAsteroidPosition, Color.LightGreen);
            spriteBatch.DrawString(lucidaConsole, "AtomBombs: " + p.AtomBombs, remainingAtomBombsPosition, Color.LightGreen);
            spriteBatch.DrawString(lucidaConsole, "Rockets: " + p.Rockets, remainingRocketsPosition, Color.LightGreen);

            spriteBatch.DrawString(lucidaConsole, "Enemies: " + CountActiveEnemies(),
                enemiesPosition, Color.LightGreen);
            spriteBatch.DrawString(lucidaConsole, "Escort: " + escort.Name,
                escortPosition, Color.LightGreen);

            if (waveDirector != null)
            {
                spriteBatch.DrawString(lucidaConsole,
                    "Wave: " + waveDirector.SpawnedWaveCount + "/"
                        + waveDirector.WaveCount,
                    wavePosition, Color.LightGreen);
            }

            if (bossShip != null && bossShip.IsActive)
            {
                spriteBatch.DrawString(lucidaConsole,
                    "BOSS: " + Math.Max(0, bossShip.Shield), bossPosition,
                    Color.OrangeRed);
            }

            if (p.Shield < 0)
            {
                spriteBatch.DrawString(lucidaConsole, "Shield: 0%", shieldPosition, Color.LightGreen);
            }
            else
            {
                spriteBatch.DrawString(lucidaConsole, "Shield: " + p.Shield + "%", shieldPosition, Color.LightGreen);
            }

            spriteBatch.End();

            spriteBatch.Begin();

            if (p.lives == 0)
            {
                //Make the menu slide into place during transitions, using a
                //power curve to make things look more interesting (this makes
                //the movement slow down as it nears the end).
                float transitionOffset = (float)Math.Pow(TransitionPosition, 2);

                //Draw the menu title.
                titlePosition.Y -= transitionOffset * 100;

                spriteBatch.DrawString(font, Resources.GameOver, titlePosition,
                    titleColor, 0, titleOrigin, titleScale, SpriteEffects.None, 0);
            }
            else if (gameWon)
            {
                //the UFO boss is down: show the victory banner before the
                //screen hands control back to the main menu
                const string winText = "You won!";
                Vector2 winSize = font.MeasureString(winText);
                Vector2 winPosition = new(
                    (ScreenManager.GraphicsDevice.Viewport.Width - winSize.X) / 2.0f,
                    (ScreenManager.GraphicsDevice.Viewport.Height - winSize.Y) / 2.0f);

                spriteBatch.DrawString(font, winText, winPosition,
                    Color.LightGreen);
            }



            /*ship trail*/
            particles.drawParticles(gameTime, ScreenManager.SpriteBatch, shipTrail, 1,
                particlesTexture);
            /*Explosions*/
            particles.drawParticles(gameTime, ScreenManager.SpriteBatch, explosion, 2,
                particlesTexture);

            spriteBatch.End();

            base.Draw(gameTime);
        }

        public void DrawPlayer(Player p)
        {
            Matrix shipTransformMatrix = p.ship.RotationMatrix
                * Matrix.CreateTranslation(p.ship.Position);
            Matrix shieldTransform = shipTransformMatrix;

            if (p.ship.IsActive)
            {
                spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque);
                DrawModel(p.ship.Model, shipTransformMatrix, p.ship.Transforms);
                spriteBatch.End();

                if (p.Shield > 0)
                {
                    spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend);
                    DrawModel(shieldModel, shieldTransform, shieldTransforms);
                    spriteBatch.End();
                }
            }
        }

        public void DrawShooting(Player p)
        {
            for (int i = 0; i < GameVariables.NumBullets; i++)
            {
                if (p.bulletList[i].IsActive)
                {
                    Matrix bulletTransform = Matrix.CreateTranslation(p.bulletList[i].position);
                    DrawModel(bulletModel, bulletTransform, bulletTransforms);
                }
            }

            for (int i = 0; i < GameVariables.NumRockets; i++)
            {
                Matrix rocketTransform =
                    p.rocketList[i].rotation *
                    Matrix.CreateRotationZ(MathHelper.Pi) *
                    Matrix.CreateTranslation(p.rocketList[i].position);

                if (p.rocketList[i].IsActive)
                {
                    DrawModel(rocketModel, rocketTransform, rocketTransforms);
                }
            }
        }

        public void DrawModel(Model model, Matrix modelTransform,
            Matrix[] absoluteBoneTransforms)
        {
            //Draw the model, a model can have multiple meshes, so loop
            foreach (ModelMesh mesh in model.Meshes)
            {
                //This is where the mesh orientation is set
                foreach (BasicEffect effect in mesh.Effects)
                {
                    effect.EnableDefaultLighting();
                    //a neutral ambient light so the models are not so dark;
                    //the p1/p2 textures already carry the team color
                    effect.AmbientLightColor = new Vector3(0.55f, 0.55f, 0.55f);
                    effect.World = absoluteBoneTransforms[mesh.ParentBone.Index] * modelTransform;
                    effect.View = camera.View;
                    camera.SetProjection(GameVariables.CameraHeight * 100.0f);
                    effect.Projection = camera.Projection;
                }
                //Draw the mesh, will use the effects set above.
                mesh.Draw();
            }
        }

        #endregion

        #endregion
    }
}
