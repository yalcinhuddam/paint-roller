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
            half _Burst;
            struct Varyings {
                float4 position : SV_POSITION;
                half4 tint : COLOR;
            };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                half3 n = UnityObjectToWorldNormal(v.normal);
                half3 eye = UNITY_MATRIX_V[2].xyz;
                half shine = pow(saturate(abs(dot(n, normalize(eye + half3(-.4,.5,-.6))))), 32);
                o.tint = v.color;
                o.tint.rgb += shine * .31 + _Burst * .52;
                o.tint.a = saturate(o.tint.a + .19 * shine + .45 * _Burst);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return i.tint; }
            ENDCG
        }
    }
}
