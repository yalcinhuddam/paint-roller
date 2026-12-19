Shader "PaintPuzzle/Water" {
	Properties {
        [HideInInspector] _Shore ("Island silhouette", 2D) = "black" {}
        [HideInInspector] _Map ("Mask coordinates", Vector) = (32,32,0.00260417,0.00127551)
        [HideInInspector] _Entry ("Entry", Float) = 1
        [HideInInspector] _Ripple ("Falling chain", Vector) = (0,0,0,0)
        [NoScaleOffset] _Caustics ("Underwater light", 2D) = "gray" {}
        [NoScaleOffset] _Flow ("Surface flow", 2D) = "gray" {}
        _TileSize ("Water pattern size", Range(200,800)) = 480
        _LightStrength ("Caustic contrast", Range(0, 2)) = 1
        _Drift ("Current speed", Range(0, 2)) = 1
        _Refraction ("Refraction", Range(0, .16)) = .075
		[HideInInspector] _QueueOffset ("_QueueOffset", Float) = 0
		[HideInInspector] _QueueControl ("_QueueControl", Float) = -1
		[HideInInspector] [NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
	}
	SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                return o;
            }

            TEXTURE2D(_Caustics); SAMPLER(sampler__Caustics);
            TEXTURE2D(_Flow); SAMPLER(sampler__Flow);
            TEXTURE2D(_Shore); SAMPLER(sampler_Shore);
            CBUFFER_START(UnityPerMaterial)
            float4 _Map, _Ripple;
            float _Entry, _TileSize, _LightStrength, _Drift, _Refraction;
            CBUFFER_END
            half4 frag(Varyings i):SV_Target
            {
                float2 screen = .5 + TransformWorldToView(i.world).xy * float2(1,-1) / unity_OrthoParams.xy;
                // Anchor both layers to the water, so they stay put when the camera reframes.
                float2 uv = i.world.xz / _TileSize;
                float time = _Time.y * _Drift;
                // These are grayscale maps. Sample independent flow directions instead
                // of using identical R and G channels to displace along a diagonal.
                half2 currents;
                currents.x = SAMPLE_TEXTURE2D(_Flow,sampler_Flow,uv * 1.58 + time * float2(.015,-.024)).r;
                currents.y = SAMPLE_TEXTURE2D(_Flow,sampler_Flow,uv.yx * 1.96 + time * float2(-.019,.017) + .41).r;
                half2 warp = currents - .255;
                float2 firstUV = uv + warp * _Refraction + time * float2(.009,.006);
                float2 crossUV = float2(.8 * uv.x + .6 * uv.y, .8 * uv.y - .6 * uv.x) * 1.43;
                crossUV += warp.yx * _Refraction * .78 + time * float2(-.007,.011);
                half a = SAMPLE_TEXTURE2D(_Caustics,sampler_Caustics,firstUV).r;
                half b = SAMPLE_TEXTURE2D(_Caustics,sampler_Caustics,crossUV).r;
                // Most of the light in the sRGB source falls below .2 in linear space.
                half ribbons = smoothstep(.024,.19,a);
                half glints = smoothstep(.062,.32,b);
                half light = ribbons * (.62 + .66 * currents.y) + glints * (.27 + .44 * ribbons);
                half depth = saturate(screen.y * .67 + screen.x * .29 + .045 + .12 * warp.x);
                half3 c = lerp(half3(.31,.83,.66), half3(.004,.408,.50), 1 - (1-depth)*(1-depth));
                c += .084 * warp.y * half3(.4,.91,.95);
                c += _LightStrength * (light - .095) * half3(.103,.19,.185);
                float2 board = i.world.xz * float2(1,-1);
                float2 shore = (board + _Map.xy + 6.2 * warp) * _Map.zw;
                float2 shift = (UNITY_MATRIX_V[0].xz * 12 + UNITY_MATRIX_V[2].xz * 23) * float2(1,-1) * _Map.zw;
                half shade = SAMPLE_TEXTURE2D_LOD(_Shore,sampler_Shore,shore - shift,3.35).r;
                half close = SAMPLE_TEXTURE2D_LOD(_Shore,sampler_Shore,shore - shift * .23,1.65).r;
                half waterline = SAMPLE_TEXTURE2D(_Shore,sampler_Shore,shore).r;
                c *= 1 - _Entry * min(.86, .54 * shade + .36 * close) * half3(.98,.88,.76);
                half rim = 1 - smoothstep(.025,.22,abs(waterline - .31));
                c += _Entry * rim * (.085 + .20 * ribbons + .08 * glints) * half3(.66,.96,1);
                if (_Ripple.w > 0)
                    c += .22 * _Ripple.w * (1 - smoothstep(0,4,abs(length(board - _Ripple.xy) - _Ripple.z)));
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
