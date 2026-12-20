Shader "PaintPuzzle/Capsule"
{
    Properties
    {
        [HideInInspector] _Bead ("Droplet", Float) = 0
        [HideInInspector] _Entry ("Entry", Float) = 1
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
                UNITY_DEFINE_INSTANCED_PROP(float4, _Pigment)
            UNITY_INSTANCING_BUFFER_END(Tiles)
            half4 _Ink, _Dry;
            float _PaintClock, _Bead, _Entry;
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
                float4 pigment = UNITY_ACCESS_INSTANCED_PROP(Tiles, _Pigment);
                if (_Bead > .5)
                {
                    // Collapse the straight section of the capsule to a unit sphere.
                    o.p = TransformObjectToHClip(v.n);
                    o.n = TransformObjectToWorldNormal(v.n);
                    o.color = pigment.rgb;
                    o.ao = 1;
                    o.finish = half3(1,0,0);
                    return o;
                }
                float4 stamp = UNITY_ACCESS_INSTANCED_PROP(Tiles, _Stamp);
                // The bottom stays rooted. The tip follows the spring in board space.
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
                // Negative weights lift the ear tips. Positive ones close the eyes.
                float finishAge = _PaintClock - _Wave.w;
                float twitch = Pulse(finishAge,.91,.16) - .24 * Pulse(finishAge,1.10,.09);
                lift += 13 * max(0,-pigment.w) * twitch;
                float blink = smoothstep(.80,.88,finishAge) * (1 - smoothstep(.96,1.06,finishAge));
                pigment.rgb = lerp(pigment.rgb, _Ink.rgb, saturate(pigment.w) * blink);
                // The shoulder broadens a little under pressure.
                radius *= 1 + clamp(-lift * .016,0,.055);
                lift -= (1 - _Entry) * 6;
                // Bend progressively towards the crown, like a flexible post.
                // Follow the local tangent so a stretched crown stays round.
                float t = saturate(v.p.y + .5);
                float2 pull = stamp.yz;
                float height = max(2, stem - depth + lift);
                float pullSq = dot(pull, pull);
                float curve = .76 * smoothstep(1, 121, pullSq) * smoothstep(4, 15, height);
                float2 drift = pull * t * (1 - curve * (1 - t));
                float2 slope = pull * (1 + curve * (2 * t - 1));
                float3 up = normalize(float3(slope.x, height, slope.y));
                float3 k = float3(up.z, 0, -up.x);
                float3 cap = v.p - float3(0, t - .5, 0);
                float stretch = saturate((sqrt(pullSq + height * height) - stem) / 8);
                radius *= 1 - .17 * stretch * (4 * t * (1 - t));
                float3 center = baseCenter + float3(drift.x, height * t, drift.y);
                float3 p = center + 2 * radius * Turn(cap,k,up.y);
                float3 n = Turn(v.n,k,up.y);
                o.p = TransformWorldToHClip(p);
                o.n = normalize(n);
                // Follow the full surface, including the rounded shoulder.
                float flow = age - (1 - saturate(.5 + .5 * v.p.y)) * .122;
                half coated = painted * smoothstep(-.025,.037,flow);
                half wet = coated * (1 - smoothstep(.09,.44,age));
                o.color = lerp(_Dry.rgb, pigment.rgb, coated);
                half brushing = smoothstep(.1,6,depth) * (1 - smoothstep(6,12,depth));
                o.finish = half3(wet + coated * (.035 + .15 * brushing), saturate(age * 2.5) - .5, crest * painted);
                o.ao = (.54 + .46 * smoothstep(-1,.73,v.p.y)) * (1 - .63*smoothstep(.05,10,depth));
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half3 n=normalize(i.n);
                // The orthographic camera has one sight line across the field.
                // Roll off the light near each silhouette, including painted caps.
                half facing = saturate(dot(n, UNITY_MATRIX_V[2].xyz));
                half3 key = normalize(half3(0,1,0) - .50 * UNITY_MATRIX_V[0].xyz + .13 * UNITY_MATRIX_V[2].xyz);
                half light = saturate(dot(n,key));
                half edge = smoothstep(.07,.88,facing);
                half shade = (.46 + .64 * light) * (.32 + .68 * edge);
                half3 albedo = i.color * lerp(shade, .46 + .61*light, _Bead);
                half wet = i.finish.x, crest = i.finish.z;
                half3 reflection = normalize(key + UNITY_MATRIX_V[2].xyz + .62 * i.finish.y * UNITY_MATRIX_V[0].xyz);
                half shine = saturate(dot(n,reflection));
                half broad = pow(shine, 6);
                half gloss = pow(shine, 32);
                half3 satin = .026 * broad * edge + (.15 * broad + .83 * gloss * gloss) * wet;
                satin += .045 * saturate(-n.y + .19) * half3(.1,.76,.85);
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
