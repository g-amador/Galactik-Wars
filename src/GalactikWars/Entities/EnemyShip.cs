#region File Description
//-----------------------------------------------------------------------------
//EnemyShip.cs
//
//Red enemy ships and blue ally ships for single-player (phase 3):
//enemies hunt the player, the ally escorts them.
//-----------------------------------------------------------------------------
#endregion

#region Using Statements
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
#endregion

namespace GalactikWars.Entities
{
    ///<summary>
    ///The manoeuvre a level 2+ wave ship flies while it dives on the pilot.
    ///Each enemy hull has its own signature pattern.
    ///</summary>
    internal enum EnemyPattern
    {
        Dive,    //straight descent with a slow slide toward the pilot
        Weave,   //sine sweep from side to side while descending
        Swoop,   //drop to the upper screen, strafe across, then dive
    }

    internal class EnemyShip
    {
        #region Fields

        public Vector3 Position = Vector3.Zero;
        public Vector3 Velocity = Vector3.Zero;
        public Matrix RotationMatrix = Matrix.CreateRotationX(MathHelper.PiOver2);
        public bool IsActive = false;
        public bool IsAlly = false;   //blue allies escort, red enemies attack
        //level 2+ wave ships dive in from the top and leave through the
        //bottom instead of wrapping around the playfield
        public bool IsWaveEnemy = false;
        //wave ships fly their hull's signature manoeuvre; PatternTime counts
        //the seconds since the ship entered the screen
        public EnemyPattern Pattern = EnemyPattern.Dive;
        public float PatternTime = 0.0f;
        //set when a swooper reaches its hold line and starts its sweep
        public bool PatternHolding = false;
        public Model Model = null;
        public Matrix[] Transforms = null;
        public Bullet[] bulletList = new Bullet[GameVariables.NumBullets];
        public int Shield = GameVariables.Shield;
        public float Radius = 1.0f;
        public float fireTimer = 0.0f;//seconds until the next shot

        private float rotation = 0.0f;

        #endregion

        #region Gets and Sets

        public float Rotation
        {
            get { return rotation; }
            set
            {
                //keep the angle in [0, 2PI), like Ship.Rotation, and rebuild
                //the matrix so the nose (matrix-backward) tracks the angle
                float newVal = value;

                while (newVal >= MathHelper.TwoPi)
                {
                    newVal -= MathHelper.TwoPi;
                }

                while (newVal < 0)
                {
                    newVal += MathHelper.TwoPi;
                }

                rotation = newVal;
                RotationMatrix = Matrix.CreateRotationX(MathHelper.PiOver2) *
                    Matrix.CreateRotationZ(rotation);
            }
        }

        #endregion

        #region Update and ShootBullet

        ///<summary>
        ///The manoeuvre an enemy hull flies, in hull order
        ///(Pencil, Wedge, Saucer).
        ///</summary>
        public static EnemyPattern PatternForHull(int hullIndex)
        {
            return hullIndex switch
            {
                1 => EnemyPattern.Weave,
                2 => EnemyPattern.Swoop,
                _ => EnemyPattern.Dive,
            };
        }

        public void Update(GameTime gameTime)
        {
            float delta = (float)gameTime.ElapsedGameTime.TotalSeconds;

            //add velocity to the current position, bleeding it off over time
            //(same motion model as the player's ship)
            Position += Velocity;
            Velocity *= 0.95f;

            //wrap around the playfield like the asteroids do; wave ships
            //instead keep diving and leave through the bottom
            if (!IsWaveEnemy)
            {
                if (Position.X > GameVariables.PlayfieldSizeX)
                {
                    Position.X -= 2 * GameVariables.PlayfieldSizeX;
                }

                if (Position.X < -GameVariables.PlayfieldSizeX)
                {
                    Position.X += 2 * GameVariables.PlayfieldSizeX;
                }

                if (Position.Y > GameVariables.PlayfieldSizeY)
                {
                    Position.Y -= 2 * GameVariables.PlayfieldSizeY;
                }

                if (Position.Y < -GameVariables.PlayfieldSizeY)
                {
                    Position.Y += 2 * GameVariables.PlayfieldSizeY;
                }
            }

            for (int i = 0; i < GameVariables.NumBullets; i++)
            {
                if (bulletList[i].IsActive)
                {
                    bulletList[i].Update(delta);
                }
            }
        }

        public bool ShootBullet()
        {
            //fire from the nose along the facing direction (same rule as the
            //player's ship: the nose is RotationMatrix.Backward)
            for (int i = 0; i < GameVariables.NumBullets; i++)
            {
                if (!bulletList[i].IsActive)
                {
                    bulletList[i].direction = RotationMatrix.Backward;
                    bulletList[i].speed = GameVariables.BulletSpeedAdjustment;
                    bulletList[i].position = Position + (200 * bulletList[i].direction);
                    bulletList[i].IsActive = true;

                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}
