// Brillo aditivo HDR para los efectos de golpe (impactos, destellos, brillo del arma cargando).
// _Intensity > 1 hace que el post-procesado (Bloom) lo haga brillar. _Solid = 1 pinta la silueta del sprite de un color.
// Agregalo a Project Settings > Graphics > Always Included Shaders (como el GUI/Text Shader) para que funcione en la build.
Shader "Ropavejero/HitGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Intensity ("Intensity", Float) = 1
        _Solid ("Solid (silueta)", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float _Intensity;
            float _Solid;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv);
                float3 rgb = lerp(t.rgb, float3(1,1,1), _Solid) * i.color.rgb * _Intensity;
                return float4(rgb, t.a * i.color.a);
            }
            ENDCG
        }
    }
}
