Shader "PolygonArsenal-TransparentRimlight" {
	Properties {
		Vector1_D23434D2 ("Fresnel Size", Range(0, 10)) = 3
		[HDR] Color_B70EC491 ("Fresnel Color", Vector) = (0.4941176,1.498039,1.427451,0)
		[HDR] Color_AD8B744C ("Albedo", Vector) = (0,0.6396674,0.9369776,0)
		[HideInInspector] _QueueOffset ("_QueueOffset", Float) = 0
		[HideInInspector] _QueueControl ("_QueueControl", Float) = -1
		[HideInInspector] [NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
	}
	SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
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

            float Vector1_D23434D2;
            half4 Color_AD8B744C, Color_B70EC491;
            half4 frag(Varyings i):SV_Target
            {
                float rim = pow(1-saturate(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(i.world))), Vector1_D23434D2);
                return half4(lerp(Color_AD8B744C.rgb, Color_B70EC491.rgb, rim)*i.color.rgb, (.2 + .8*rim)*i.color.a);
            }
            ENDHLSL
        }
    }
}
