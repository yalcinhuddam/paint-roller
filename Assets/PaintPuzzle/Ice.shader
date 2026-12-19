Shader "RotateCarve/Ice"
{
    Properties { _Burst ("Break flash", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite On
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Burst, _Crack;
            struct Varyings {
                float4 position : SV_POSITION;
                half4 tint : COLOR;
                float along : TEXCOORD0;
            };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                half3 n = UnityObjectToWorldNormal(v.normal);
                half3 eye = UNITY_MATRIX_V[2].xyz;
                half shine = pow(saturate(abs(dot(n, normalize(eye + half3(-.4,.5,-.6))))), 32);
                o.along = v.texcoord.x;
                o.tint = v.color;
                o.tint.rgb += shine * .31 + _Burst * .52;
                if (v.color.a > .01) o.tint.a = saturate(o.tint.a + .12 * shine + .45 * _Burst);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half streak = 1 - smoothstep(.01, .05, abs(i.along - .73));
                if (i.tint.a < .01)
                {
                    half crack = 1 - smoothstep(_Crack, _Crack + .045, i.along);
                    return lerp(half4(.1,.68,.94,.43), half4(.70,.97,1,.82), crack);
                }
                i.tint.rgb += .26 * streak;
                return i.tint;
            }
            ENDCG
        }
    }
}
