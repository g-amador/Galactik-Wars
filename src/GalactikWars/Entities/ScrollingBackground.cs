#region File Description
//-----------------------------------------------------------------------------
//ScrollingBackground.cs
//
//A starfield backdrop: the background of the Raptor-style level 2 (phase 3).
//The texture is sampled with linear wrapping, so one stretched quad tiles
//vertically with no double-draw math. It can either loop forever or fly the
//strip from its start to its end exactly once per level.
//-----------------------------------------------------------------------------
#endregion

#region Using Statements
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
#endregion

namespace GalactikWars.Entities
{
    public class ScrollingBackground
    {
        #region Fields

        //how fast the stars travel down the screen, in pixels per second;
        //the Raptor level reads better at a statelier pace, and the waves
        //are paced against the traversal progress, so this also sets how
        //long the level takes
        private const float ScrollSpeed = 80.0f;

        private Texture2D texture;

        //scroll position in texture pixels, always kept in [0, Height)
        private float scrollY;

        //level 2 runs the strip from its start to its end exactly once and
        //then holds there, so the boss can wait at the end of the level
        private bool traverseOnce;
        private float progress;

        #endregion

        #region Properties

        ///<summary>
        ///True once a one-shot traversal has covered the whole strip; the
        ///backdrop stays on its last frame from then on.
        ///</summary>
        public bool IsComplete { get; private set; }

        ///<summary>
        ///How far the one-shot traversal has gone, from 0 (start of the
        ///strip) to 1 (end of the strip).
        ///</summary>
        public float Progress => traverseOnce ? progress : 0.0f;

        #endregion

        #region Initialization

        ///<summary>
        ///Binds the backdrop. Pass <paramref name="traverseOnce"/> to fly the
        ///strip from start to end once per level instead of looping forever.
        ///</summary>
        public void LoadContent(GraphicsDevice device, Texture2D backgroundTexture,
            bool traverseOnce = false)
        {
            texture = backgroundTexture;
            this.traverseOnce = traverseOnce;
            ResetTraversal();
        }

        ///<summary>
        ///Puts the strip back at its start, ready for the next level.
        ///</summary>
        public void ResetTraversal()
        {
            scrollY = 0.0f;
            progress = 0.0f;
            IsComplete = false;
        }

        ///<summary>
        ///Releases the reference only: the gameplay screen owns (and disposes)
        ///the texture loaded through the content pipeline.
        ///</summary>
        public void UnLoadContent()
        {
            texture = null;
        }

        #endregion

        #region Update and Draw

        public void Update(GameTime gameTime)
        {
            if (texture == null || IsComplete)
            {
                return;
            }

            float step = ScrollSpeed * (float)gameTime.ElapsedGameTime.TotalSeconds;

            if (traverseOnce)
            {
                //fly the strip from its start to its end exactly once, then
                //stop; the boss waits at the end of the level
                progress += step / texture.Height;

                if (progress >= 1.0f)
                {
                    progress = 1.0f;
                    IsComplete = true;
                }

                return;
            }

            //looping backdrop: walk backwards through the texture so the stars
            //move down the screen (the ship is flying up, Raptor-style)
            scrollY -= step;

            while (scrollY < 0.0f)
            {
                scrollY += texture.Height;
            }
        }

        ///<summary>
        ///Draws the starfield stretched over the whole viewport. The sprite
        ///batch must use <see cref="SamplerState.LinearWrap"/> so the source
        ///rectangle can run past the texture height and wrap seamlessly.
        ///</summary>
        public void Draw(SpriteBatch batch)
        {
            if (texture == null)
            {
                return;
            }

            Viewport viewport = batch.GraphicsDevice.Viewport;

            if (viewport.Width <= 0 || viewport.Height <= 0)
            {
                return;
            }

            //fit the texture to the window width, then take exactly one
            //screen-height slice of it (two slices when the window is taller
            //than it is wide)
            float scale = (float)viewport.Width / texture.Width;
            int sourceHeight = (int)Math.Ceiling(viewport.Height / scale);
            sourceHeight = Math.Max(sourceHeight, 1);

            int sourceY;

            if (traverseOnce)
            {
                //one-shot traversal: start on the bottom slice of the strip
                //and slide up to the top (so the stars move down the screen,
                //Raptor-style), then hold on the last slice where the boss
                //waits
                int maxOffset = Math.Max(texture.Height - sourceHeight, 0);
                sourceY = (int)MathHelper.Clamp((1.0f - progress) * maxOffset,
                    0.0f, maxOffset);
            }
            else
            {
                sourceY = (int)scrollY;
            }

            batch.Draw(
                texture,
                new Rectangle(0, 0, viewport.Width, viewport.Height),
                new Rectangle(0, sourceY, texture.Width, sourceHeight),
                Color.White);
        }

        #endregion
    }
}
