// Two-tone toon surface plus an inverted-hull outline tinted from the surface colour. Built-in pipeline, gamma or linear project.
Shader "GameFoundation/CharacterToon"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        _Color ("Tint; alpha below 1 thins the body with a dot pattern", Color) = (1,1,1,1)
        _Lit ("Lit level", Range(0,2)) = 1.08
        _Shade ("Shade level", Range(0,2)) = 0.83
        _LineWidth ("Line width (m)", Float) = 0.0024
        _LineMinPixels ("Line minimum width (px)", Float) = 1
        _LineSaturation ("Line saturation", Range(0,3)) = 1.5
        _LineBrightness ("Line brightness", Range(0,1)) = 0.26
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "AutoLight.cginc"
    sampler2D _MainTex; float4 _MainTex_ST;
    half4 _Color;
    half _Lit, _Shade, _LineSaturation, _LineBrightness; float _LineWidth, _LineMinPixels;
    half3 ToLinear(half3 c)
    {
        #ifdef UNITY_COLORSPACE_GAMMA
        return GammaToLinearSpace(c);
        #else
        return c;
        #endif
    }
    half3 ToOutput(half3 c)
    {
        #ifdef UNITY_COLORSPACE_GAMMA
        return LinearToGammaSpace(saturate(c));
        #else
        return c;
        #endif
    }
    // Dots instead of blending, so arms and legs never show through the body.
    void Thin(float4 pos)
    {
        float2 p=fmod(floor(pos.xy),2); clip(_Color.a-(abs(p.x-p.y)*.5+p.y*.25+.125));
    }
    ENDCG
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1; UNITY_FOG_COORDS(2) SHADOW_COORDS(3) };
            v2f vert(appdata_base v)
            {
                v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=TRANSFORM_TEX(v.texcoord,_MainTex);
                o.n=UnityObjectToWorldNormal(v.normal); UNITY_TRANSFER_FOG(o,o.pos); TRANSFER_SHADOW(o); return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                Thin(i.pos); half3 c=ToLinear(tex2D(_MainTex,i.uv).rgb*_Color.rgb);
                half lit=smoothstep(-.17,.17,dot(normalize(i.n),_WorldSpaceLightPos0.xyz));
                half3 sun=ToLinear(_LightColor0.rgb); sun/=max(max(sun.r,sun.g),max(sun.b,.001));
                fixed4 r=fixed4(ToOutput(c*lerp(_Shade,_Lit,lit)*lerp(1,sun,.5)),1);
                UNITY_APPLY_FOG(i.fogCoord,r); return r;
            }
            ENDCG
        }
        Pass
        {
            Name "OUTLINE" Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert(appdata_base v)
            {
                v2f o; float3 w=mul(unity_ObjectToWorld,v.vertex).xyz; float3 n=UnityObjectToWorldNormal(v.normal);
                // Metres covered by one pixel at this depth; keeps the line visible when the character is small on screen.
                float pixel=2*UnityWorldToClipPos(w).w/(abs(UNITY_MATRIX_P._m11)*_ScreenParams.y);
                o.pos=UnityWorldToClipPos(w+n*max(_LineWidth,_LineMinPixels*pixel));
                o.uv=TRANSFORM_TEX(v.texcoord,_MainTex); UNITY_TRANSFER_FOG(o,o.pos); return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                Thin(i.pos); half3 c=ToLinear(tex2D(_MainTex,i.uv).rgb*_Color.rgb); half l=dot(c,half3(.2126,.7152,.0722));
                fixed4 r=fixed4(ToOutput(max(lerp(l.xxx,c,_LineSaturation),0)*_LineBrightness),1);
                UNITY_APPLY_FOG(i.fogCoord,r); return r;
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
