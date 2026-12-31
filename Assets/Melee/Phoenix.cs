using UnityEngine;

namespace UQM.Melee
{
    sealed partial class SpaceView
    {
        void Phoenix(Ship ship)
        {
            // pkunk.c phoenix_transition leaves one filled hull every 20 pixels.
            // Reconstruct the stamps from combat time, including after a load.
            const int steps=Ship.PhoenixFrames, lifetime=12;
            float frame=Mathf.Max(0,(float)((arena.TimeAt(alpha)-ship.rebirthTime+outro)*24));
            if (frame>=steps-1+lifetime) return;

            Vector2 center=Point(ship.rebirthPosition);
            Vector2 bow=ship.rebirthForward, right=Arena.Right(bow);
            Vector2 diagonal=(bow+right).normalized;
            for (int i=0; i<steps && i<=frame; i++)
            {
                float age=frame-i;
                if (age>=lifetime) continue;

                // spawn_phoenix_trail cools from RGB15 (31,21,0) through
                // red to (11,0,0). Fade the final stamp into the star field.
                int shade=(int)age;
                int red=31-4*Mathf.Max(0,shade-6);
                int green=Mathf.Max(0,Mathf.FloorToInt(21-3.5f*shade));
                var color=new Color(red/31f,green/31f,0,Mathf.Min(1,lifetime-age)).linear;
                Vector2 offset=diagonal*((steps-i)*20);
                for (int arm=0; arm<4; arm++)
                {
                    Vector2 at=center+offset;
                    // Keep the stamps behind live hulls as they cross the trail.
                    // The mask is 28 x 20 combat pixels, centered 1.5 ahead of the pivot.
                    Glow(at,22,new Color(color.r,color.g,0,.16f*color.a));
                    Quad(at+bow*1.5f,right*14,bow*10,color,33,depth:8);
                    offset=Arena.Right(offset);
                }
            }

            float flash=Mathf.Clamp01(1-Mathf.Abs(frame-steps)/3);
            if (flash>0) Glow(center,34,new Color(1,.38f,.045f,flash*.65f));
        }
    }
}
