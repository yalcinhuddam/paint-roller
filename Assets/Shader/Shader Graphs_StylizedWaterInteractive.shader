Shader "Shader Graphs/StylizedWaterInteractive" {
	Properties {
		Color_27D4D743 ("Main Tint", Vector) = (0.2735849,0.8226658,1,0)
		[NoScaleOffset] Texture2D_37AAFE25 ("Noise Texture", 2D) = "white" {}
		[NoScaleOffset] Texture2D_B66AF0E1 ("Distortion Texture", 2D) = "white" {}
		Vector1_80CAEB23 ("Noise/Distort Scale", Range(0.01, 20)) = 0.3
		Vector1_8E5091B8 ("NoiseDistortion", Float) = -0.33
		Vector1_3B48FD24 ("Foam Thickness", Float) = -0.27
		Vector1_39D35881 ("Foam Cutoff", Range(0, 1)) = 1
		Vector1_981A3A67 ("Foam Cutoff Softness", Range(0, 1)) = 0.3
		Color_51A4B6EC ("Edge Color", Vector) = (0,0.7135715,1,0)
		Color_C347D0B ("Depth Color", Vector) = (0.4549662,0.6634097,0.6792453,0)
		Vector1_5AE4170F ("Noise Scroll Speed", Float) = 0.15
		Vector1_2E11270D ("Refraction Distortion", Float) = 0.03
		Vector1_ECB3F2B8 ("Ripple Cutoff", Range(0, 1)) = 0.4
		Vector1_C1C7D298 ("Depth Offset Coloring", Range(0, 1)) = 0.767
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half4 color:COLOR; float fog:TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.color = v.color;
                return o;
            }

            TEXTURE2D(Texture2D_37AAFE25); SAMPLER(sampler_Texture2D_37AAFE25);
            TEXTURE2D(Texture2D_B66AF0E1); SAMPLER(sampler_Texture2D_B66AF0E1);
            CBUFFER_START(UnityPerMaterial)
            half4 Color_27D4D743, Color_51A4B6EC, Color_C347D0B;
            float Vector1_80CAEB23, Vector1_5AE4170F, Vector1_8E5091B8, Vector1_39D35881, Vector1_981A3A67;
            CBUFFER_END
            half4 frag(Varyings i):SV_Target
            {
                float2 uv = i.world.xz * Vector1_80CAEB23;
                float time = _Time.y * Vector1_5AE4170F;
                float2 warp = SAMPLE_TEXTURE2D(Texture2D_B66AF0E1,sampler_Texture2D_B66AF0E1,uv.yx - time * .18).rg - .5;
                half n = SAMPLE_TEXTURE2D(Texture2D_37AAFE25,sampler_Texture2D_37AAFE25,uv + warp * Vector1_8E5091B8 + time * .25).r;
                half3 c = lerp(Color_27D4D743.rgb, Color_C347D0B.rgb, n * .42);
                half softness = max(.01,Vector1_981A3A67);
                half foam = smoothstep(Vector1_39D35881-softness,Vector1_39D35881,n);
                c = lerp(c, Color_51A4B6EC.rgb, foam * .65);
                return half4(MixFog(c, i.fog),1);
            }
            ENDHLSL
        }
    }
}
