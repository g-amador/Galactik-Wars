#region File Description
//-----------------------------------------------------------------------------
//WaveDirector.cs
//
//Scripted waves for the Raptor-style scrolling levels (level 2+, phase 3).
//Each wave sends a mix of enemy ships and asteroids in from the top of the
//screen. Waves are gated by the starfield traversal progress and wait for the
//previous wave to clear, so the level plays as a sequence instead of a single
//endless stream. The gameplay screen owns the real ships and asteroids; the
//director only decides what to spawn and when.
//-----------------------------------------------------------------------------
#endregion

#region Using Statements
using System;
using System.Collections.Generic;
#endregion

namespace GalactikWars.Entities
{
    ///<summary>The kinds of unit a wave can send in from above.</summary>
    internal enum WaveSpawnKind
    {
        EnemyShip,
        LargeAsteroid,
        SmallAsteroid,
    }

    ///<summary>One unit a wave wants the gameplay screen to create.</summary>
    internal struct WaveSpawn
    {
        public WaveSpawnKind Kind;

        ///<summary>Enemy ships only: index into the hull list (Pencil/Wedge/Saucer).</summary>
        public int HullIndex;

        ///<summary>Horizontal entry position, -1 (left edge) to 1 (right edge).</summary>
        public float OffsetX;
    }

    internal class WaveDirector
    {
        #region Fields

        private struct PlannedSpawn
        {
            public WaveSpawn Spawn;
            public float Delay;
        }

        private struct Wave
        {
            public float TriggerProgress;
            public PlannedSpawn[] Spawns;
        }

        private readonly List<Wave> waves = [];
        private readonly List<PlannedSpawn> pending = [];
        private int nextWaveIndex;

        #endregion

        #region Properties

        ///<summary>How many waves this level scripts in total.</summary>
        public int WaveCount => waves.Count;

        ///<summary>How many waves have started so far.</summary>
        public int SpawnedWaveCount => nextWaveIndex;

        ///<summary>True once the last wave has started and every unit is spawned.</summary>
        public bool AllWavesSpawned =>
            nextWaveIndex >= waves.Count && pending.Count == 0;

        #endregion

        #region Initialization

        ///<summary>
        ///Builds the wave script for a scrolling level. Levels above the first
        ///scrolling one add one enemy ship and one asteroid to every wave.
        ///</summary>
        public WaveDirector(int level)
        {
            int extra = Math.Max(0, level - GameVariables.FirstScrollingLevel);

            BuildLevel(extra);
        }

        private static PlannedSpawn Enemy(int hullIndex, float offsetX,
            float delay)
        {
            return new PlannedSpawn
            {
                Spawn = new WaveSpawn
                {
                    Kind = WaveSpawnKind.EnemyShip,
                    HullIndex = hullIndex,
                    OffsetX = offsetX,
                },
                Delay = delay,
            };
        }

        private static PlannedSpawn AsteroidSpawn(bool large, float offsetX,
            float delay)
        {
            return new PlannedSpawn
            {
                Spawn = new WaveSpawn
                {
                    Kind = large
                        ? WaveSpawnKind.LargeAsteroid
                        : WaveSpawnKind.SmallAsteroid,
                    OffsetX = offsetX,
                },
                Delay = delay,
            };
        }

        private void AddWave(float triggerProgress, params PlannedSpawn[] spawns)
        {
            waves.Add(new Wave
            {
                TriggerProgress = triggerProgress,
                Spawns = spawns,
            });
        }

        private void BuildLevel(int extra)
        {
            //the trigger progress is a fraction of the starfield strip, so
            //the waves pace themselves against the backdrop
            AddWave(0.04f,
                Enemy(0, -0.45f, 0.0f),
                Enemy(1, 0.45f, 0.35f),
                AsteroidSpawn(false, -0.65f, 0.7f),
                AsteroidSpawn(false, 0.0f, 1.0f),
                AsteroidSpawn(false, 0.65f, 1.3f));

            AddWave(0.22f,
                Enemy(2, -0.5f, 0.0f),
                Enemy(0, 0.0f, 0.3f),
                Enemy(1, 0.5f, 0.6f),
                AsteroidSpawn(true, -0.35f, 0.9f),
                AsteroidSpawn(true, 0.35f, 1.2f),
                AsteroidSpawn(false, 0.7f, 1.5f));

            AddWave(0.42f,
                Enemy(1, -0.4f, 0.0f),
                Enemy(2, 0.4f, 0.4f),
                AsteroidSpawn(true, 0.0f, 0.7f),
                AsteroidSpawn(false, -0.7f, 0.95f),
                AsteroidSpawn(false, -0.25f, 1.2f),
                AsteroidSpawn(false, 0.25f, 1.45f),
                AsteroidSpawn(false, 0.7f, 1.7f));

            AddWave(0.62f,
                Enemy(0, -0.6f, 0.0f),
                Enemy(1, 0.0f, 0.3f),
                Enemy(2, 0.6f, 0.6f),
                AsteroidSpawn(true, -0.55f, 0.9f),
                AsteroidSpawn(true, 0.55f, 1.2f),
                AsteroidSpawn(false, 0.15f, 1.5f));

            AddWave(0.82f,
                Enemy(2, -0.55f, 0.0f),
                Enemy(0, 0.0f, 0.3f),
                Enemy(1, 0.55f, 0.6f),
                AsteroidSpawn(true, -0.65f, 1.0f),
                AsteroidSpawn(true, 0.0f, 1.25f),
                AsteroidSpawn(true, 0.65f, 1.5f),
                AsteroidSpawn(false, -0.35f, 1.7f),
                AsteroidSpawn(false, 0.35f, 1.9f));

            //each level after the first scrolling one adds one more enemy and
            //one more asteroid per wave, so the gauntlet keeps growing
            if (extra > 0)
            {
                for (int w = 0; w < waves.Count; w++)
                {
                    List<PlannedSpawn> spawns = [.. waves[w].Spawns];

                    for (int i = 0; i < extra; i++)
                    {
                        float offset = -0.6f + 0.3f * ((i + w) % 5);

                        spawns.Add(Enemy((i + w) % ShipProfile.HullCount,
                            offset, 2.0f + 0.3f * i));
                        spawns.Add(AsteroidSpawn(false, -offset,
                            2.3f + 0.3f * i));
                    }

                    waves[w] = new Wave
                    {
                        TriggerProgress = waves[w].TriggerProgress,
                        Spawns = spawns.ToArray(),
                    };
                }
            }
        }

        #endregion

        #region Update

        ///<summary>
        ///Runs the wave script. <paramref name="progress"/> is the starfield
        ///traversal (0 start, 1 end) and <paramref name="fieldClear"/> says
        ///whether the previous wave's ships and asteroids are all gone. The
        ///director calls <paramref name="spawn"/> for every unit that is due.
        ///</summary>
        public void Update(float delta, float progress, bool fieldClear,
            Action<WaveSpawn> spawn)
        {
            if (spawn == null)
            {
                throw new ArgumentNullException(nameof(spawn));
            }

            //start the next wave once the strip has reached its trigger and
            //the previous wave has cleared
            if (pending.Count == 0 && fieldClear && nextWaveIndex < waves.Count
                && progress >= waves[nextWaveIndex].TriggerProgress)
            {
                foreach (PlannedSpawn planned in waves[nextWaveIndex].Spawns)
                {
                    pending.Add(planned);
                }

                nextWaveIndex += 1;
            }

            //release the queued spawns whose delay has elapsed, in wave order
            for (int i = 0; i < pending.Count;)
            {
                PlannedSpawn planned = pending[i];
                planned.Delay -= delta;

                if (planned.Delay > 0.0f)
                {
                    pending[i] = planned;
                    i++;
                }
                else
                {
                    pending.RemoveAt(i);
                    spawn(planned.Spawn);
                }
            }
        }

        #endregion
    }
}
