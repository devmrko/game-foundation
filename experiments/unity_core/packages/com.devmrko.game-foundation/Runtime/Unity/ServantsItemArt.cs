#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;
namespace GameFoundation.Unity
{
    // Example-owned mappings; gameplay authority remains in the kit.
    public static class ServantsItemArt
    {
        private static readonly Dictionary<string,Sprite> Cache=new Dictionary<string,Sprite>();
        public static Sprite Get(string id)
        {
            id=id??"";if(Cache.TryGetValue(id,out var sprite))return sprite;
            if(id=="")sprite=ProceduralSprites2D.CreateTreasureBox();
            else if(id=="water")sprite=ProceduralSprites2D.CreateWaterPuddle();
            else sprite=Draw(id);
            Cache[id]=sprite;return sprite;
        }
        private static bool Polygon(Vector2 p,Vector2[] vertices)
        {
            bool inside=false;for(int i=0,j=vertices.Length-1;i<vertices.Length;j=i++)
            {var a=vertices[i];var b=vertices[j];if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;}return inside;
        }
        private static float Line(Vector2 p,Vector2 a,Vector2 b)
        {var d=b-a;return Vector2.Distance(p,a+d*Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude));}
        private static Sprite Draw(string id)
        {
            var texture=new Texture2D(96,96,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
            var bolt=new[]{new Vector2(.02f,.86f),new Vector2(-.60f,-.10f),new Vector2(-.06f,-.10f),new Vector2(-.15f,-.86f),new Vector2(.60f,.10f),new Vector2(.06f,.10f)};
            var shield=new[]{new Vector2(-.63f,.70f),new Vector2(.63f,.70f),new Vector2(.54f,-.14f),new Vector2(0,-.83f),new Vector2(-.54f,-.14f)};
            for(int y=0;y<96;y++)for(int x=0;x<96;x++)
            {
                var p=new Vector2((x-47.5f)/48f,(y-47.5f)/48f);var c=Color.clear;
                if(id=="boost"&&Polygon(p,bolt))c=new Color(1,.80f,.24f);
                else if(id=="shield"&&Polygon(p,shield))c=Polygon(p/.79f,shield)?new Color(.25f,.76f,.95f):new Color(1,.85f,.42f);
                else if(id=="sleep"&&Vector2.Distance(p,new Vector2(-.1f,0))<.73f&&Vector2.Distance(p,new Vector2(.28f,.23f))>.66f)c=new Color(.78f,.65f,1);
                else if(id=="shrink")
                {
                    for(int sign=-1;sign<=1;sign+=2){var q=p*sign;float d=Mathf.Min(Line(q,new Vector2(.72f,.72f),new Vector2(.16f,.16f)),Mathf.Min(Line(q,new Vector2(.16f,.16f),new Vector2(.16f,.56f)),Line(q,new Vector2(.16f,.16f),new Vector2(.56f,.16f))));if(d<.085f)c=new Color(1,.47f,.58f);}
                }
                texture.SetPixel(x,y,c);
            }
            texture.Apply();return Sprite.Create(texture,new Rect(0,0,96,96),new Vector2(.5f,.5f),96);
        }
    }
}
#endif
