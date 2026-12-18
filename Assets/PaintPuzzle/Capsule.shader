Shader "PaintPuzzle/Capsule"
{
    Properties
    {
        _Ink ("Paint", Color) = (1,.1,.35,1)
        _Dry ("Unpainted", Color) = (1,.98,.918,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            UNITY_INSTANCING_BUFFER_START(Tiles)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Stamp)
            UNITY_INSTANCING_BUFFER_END(Tiles)
            half4 _Ink, _Dry;
            struct Input {float3 p:POSITION; float3 n:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Output {float4 p:SV_POSITION; half3 n:TEXCOORD0; half3 color:TEXCOORD1; half ao:TEXCOORD2; half wet:TEXCOORD3;};
            float3 Turn(float3 v, float3 k, float cosine)
            {
                float3 perpendicular = cross(k, v);
                return v + perpendicular + cross(k, perpendicular) / (1 + cosine);
            }
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float4 stamp = UNITY_ACCESS_INSTANCED_PROP(Tiles, _Stamp);
                // Each instance is an axis-aligned capsule. Keep the lower hemisphere
                // anchored and rotate both caps to follow the displaced stem.
                float4x4 m = GetObjectToWorldMatrix();
                float radius = m._m00 * .5;
                float stem = 2 * (m._m11 - radius);
                float depth = clamp(stamp.w, -5, stem - 2);
                float3 baseCenter = m._m03_m13_m23 - float3(0, stem * .5, 0);
                float3 axis = float3(stamp.y, stem - depth, stamp.z);
                float3 up = normalize(axis);
                // Shortest rotation from (0,1,0) to up, shared by normals and cap offsets.
                float3 k = float3(up.z, 0, -up.x);
                float t = saturate(v.p.y + .5);
                float3 cap = v.p - float3(0, t - .5, 0);
                float3 p = baseCenter + axis * t + 2 * radius * Turn(cap,k,up.y);
                float3 n = Turn(v.n,k,up.y);
                Output o;
                o.p = TransformWorldToHClip(p);
                o.n = normalize(n);
                // Colour reaches the crown first, then flows down the sides.
                float age = (_Time.y + 1) - stamp.x;
                half coated = step(.5,stamp.x) * smoothstep(-.037,.042,age - (1-t)*.055);
                o.color = lerp(_Dry.rgb, _Ink.rgb, coated);
                o.wet = coated * (1 - smoothstep(.03,.23,age));
                o.ao = (.36 + .64 * smoothstep(-.8,.68,v.p.y)) * (1 - .58*saturate(depth/14));
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half3 n=normalize(i.n);
                half light=saturate(dot(n,half3(-.26,.94,-.22)));
                half3 albedo=i.color * (.46 + .61*light);
                half gloss = pow(saturate(dot(n,half3(-.26,.88,-.39))),24);
                return half4((albedo + gloss * i.wet * .18)*i.ao,1);
            }
            ENDHLSL
        }
    }
}
