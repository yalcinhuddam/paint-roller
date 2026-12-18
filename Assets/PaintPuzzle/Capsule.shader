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
            float _PaintClock, _Bead;
            float4 _Wave;
            struct Input {float3 p:POSITION; float3 n:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Output {float4 p:SV_POSITION; half3 n:TEXCOORD0; half3 color:TEXCOORD1; half ao:TEXCOORD2; half3 finish:TEXCOORD3;};
            float3 Turn(float3 v, float3 k, float cosine)
            {
                float3 perpendicular = cross(k, v);
                return v + perpendicular + cross(k, perpendicular) / (1 + cosine);
            }
            float Pulse(float age, float peak, float width)
            {
                float x = saturate(1 - abs(age - peak) / width);
                return x * x * (3 - 2*x);
            }

            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                if (_Bead > .5)
                {
                    // Collapse the straight section of the capsule to a unit sphere.
                    o.p = TransformObjectToHClip(v.n);
                    o.n = TransformObjectToWorldNormal(v.n);
                    o.color = _Ink.rgb;
                    o.ao = 1;
                    o.finish = half3(1,0,0);
                    return o;
                }
                float4 stamp = UNITY_ACCESS_INSTANCED_PROP(Tiles, _Stamp);
                // Each instance is an axis-aligned capsule. Keep the lower hemisphere
                // anchored and rotate both caps to follow the displaced stem.
                float4x4 m = GetObjectToWorldMatrix();
                float radius = m._m00 * .5;
                float stem = 2 * (m._m11 - radius);
                float depth = clamp(stamp.w, -5, stem - 2);
                float3 baseCenter = m._m03_m13_m23 - float3(0, stem * .5, 0);
                float age = _PaintClock - stamp.x;
                float painted = step(.5,stamp.x);
                float beat = _PaintClock - _Wave.w - length(baseCenter.xz - _Wave.xy) * _Wave.z;
                float crest = Pulse(beat,.135,.135);
                float bounce = -2.6 * Pulse(age,.055,.055) + 3.1 * Pulse(age,.19,.105)
                             - .76 * Pulse(age,.325,.075);
                // Let the roller hold a compressed cap down until it passes.
                float lift = (bounce * (1 - smoothstep(1,10,depth)) + 8 * crest
                             - 1.25 * Pulse(beat,.298,.08)) * painted;
                // The shoulder broadens a little under pressure.
                radius *= 1 + clamp(-lift * .016,0,.055);
                float3 axis = float3(stamp.y, stem - depth + lift, stamp.z);
                float3 up = normalize(axis);
                // Shortest rotation from (0,1,0) to up, shared by normals and cap offsets.
                float3 k = float3(up.z, 0, -up.x);
                float t = saturate(v.p.y + .5);
                float3 cap = v.p - float3(0, t - .5, 0);
                float3 p = baseCenter + axis * t + 2 * radius * Turn(cap,k,up.y);
                float3 n = Turn(v.n,k,up.y);
                o.p = TransformWorldToHClip(p);
                o.n = normalize(n);
                // Follow the full surface, including the rounded shoulder.
                float flow = age - (1 - saturate(.5 + .5 * v.p.y)) * .122;
                half coated = painted * smoothstep(-.025,.037,flow);
                half wet = coated * (1 - smoothstep(.09,.44,age));
                o.color = lerp(_Dry.rgb, _Ink.rgb, coated);
                o.finish = half3(wet, saturate(age * 2.5) - .5, crest * painted);
                o.ao = (.72 + .28 * smoothstep(-1,.6,v.p.y)) * (1 - .46*saturate(depth/14));
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half3 n=normalize(i.n);
                // The orthographic camera has one sight line across the field.
                // Roll off the light near each silhouette, including painted caps.
                half facing = saturate(dot(n, UNITY_MATRIX_V[2].xyz));
                half light = saturate(dot(n,half3(-.19,.88,-.43)));
                half edge = smoothstep(.12,.91,facing);
                half shade = (.81 + .225 * light) * (.40 + .60 * edge);
                half3 albedo = i.color * lerp(shade, .46 + .61*light, _Bead);
                half wet = i.finish.x, crest = i.finish.z;
                half3 reflection = normalize(half3(-.32 + i.finish.y, .87, -.38));
                half shine = saturate(dot(n,reflection));
                half broad = pow(shine, 6);
                half gloss = pow(shine, 32);
                half3 satin = (.14 * broad + .45 * gloss) * wet;
                satin += (.055 + .255 * broad + .24 * gloss) * crest;
                // Wet paint retains the soft separation between neighbouring caps.
                satin *= lerp(.73 + .27 * edge, 1, _Bead);
                satin += _Bead * (.68 * gloss + .16 * broad + .12 * (1 - light));
                return half4((albedo + satin) * i.ao,1);
            }
            ENDHLSL
        }
    }
}
