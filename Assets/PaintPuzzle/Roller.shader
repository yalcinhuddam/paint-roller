Shader "PaintPuzzle/Roller"
{
    Properties {
        _Enamel ("Enamel", Color) = (0.04, 0.8, 0.78, 1)
        _Contour ("Cutter outline", Float) = 0
        _Opacity ("Opacity", Range(0,1)) = 1
    }
    SubShader {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        CGINCLUDE
            #include "UnityCG.cginc"

            half3 _Enamel;
            half _Opacity;
            float4 _Glint;
            float _Contour;
            struct Input {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float2 surface : TEXCOORD0;
            };
        ENDCG
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                float2 surface : TEXCOORD1;
                float3 local : TEXCOORD2;
                float3 toEye : TEXCOORD3;
                half3 color : COLOR;
            };
            Varyings vert(Input v)
            {
                Varyings o;
                o.position = v.color.a > .5 ? UnityObjectToClipPos(v.vertex) : float4(0,0,0,1);
                o.normal = UnityObjectToWorldNormal(v.normal).xzy * half3(1,1,-1);
                o.toEye = UNITY_MATRIX_V[2].xzy * half3(1,1,-1);
                o.local = v.vertex.xyz;
                o.surface = v.surface;
                o.color = v.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.color = GammaToLinearSpace(o.color);
                #endif
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Keep depth testing against the board during the exit fade.
                if (_Opacity < 1)
                    clip(_Opacity - frac(52.982 * frac(dot(floor(i.position.xy), float2(.06711,.00584)))));
                half3 n = normalize(i.normal);
                half3 light = normalize(half3(0,0,-1) - .6 * UNITY_MATRIX_V[0].xzy * half3(1,1,-1) + .14 * i.toEye);
                half3 view = normalize(i.toEye);
                half3 h = normalize(light + view);
                half3 reflection = reflect(-view, n);
                half paint = i.surface.x, metal = saturate(i.surface.y);
                half3 albedo = lerp(i.color.rgb, _Enamel, paint);
                half diffuse = .43 + .69 * saturate(dot(n, light));
                half3 base = albedo * diffuse;

                // Broad sky reflection and a narrow studio strip on the polished steel.
                half band = reflection.y - .28 * reflection.x;
                half sky = smoothstep(-.25, .32, band);
                half strip = 1 - smoothstep(.06, .25, abs(band - .58));
                half3 chrome = lerp(half3(.29,.35,.4), half3(.92,1,1.06), sky);
                chrome += .55 * strip + .32 * (1 - smoothstep(.02,.17,abs(band + .64)));
                base = lerp(base, albedo * chrome, metal);
                half spec = pow(saturate(dot(n,h)), 36);
                half rim = pow(1 - saturate(dot(n,view)), 3);
                half gloss = .04 + .29 * paint * (1 - metal) + .32 * metal;
                base += gloss * (spec + .28 * rim + .18 * strip);
                // Roll the brightest steel highlights off before they clip to white.
                half3 hot = max(0, base - .74);
                base -= _Contour * metal * (hot - hot / (1 + 4 * hot));
                // A long soft highlight on the enamel and a crisp catchlight
                // along the rolled bevel, driven by the actual view direction.
                half edge = 1 - abs(n.z);
                half sheen = 1 - smoothstep(.04, .38, abs(reflection.x + .52*reflection.y - .24));
                base += _Contour * (.036 * sheen * paint + .26 * edge * strip * (paint + metal));
                if (metal > .5 && _Contour > .5)
                {
                    half gold = dot(n,h);
                    base = albedo * (.32 + .75 * sky + .46 * strip);
                    base += half3(1,.85,.5) * (.84 * pow(saturate(gold), 20) + .36 * strip);
                }
                base += _Glint.w * (1 - smoothstep(0, .19, abs(dot(i.local.xy, _Glint.xy) - _Glint.z)));
                // A soft bounce on the rounded shoulders gives way to occlusion
                // under the casing. Use model height so the gradient turns with the arm.
                half height = smoothstep(-10, 1, -i.local.z);
                half side = _Contour * edge;
                half bounce = saturate(.5 - .5*n.x);
                base += side * (.025 + .09*paint) * bounce * albedo;
                base *= 1 - side * (.46 - .31*height);
                return half4(base, _Opacity);
            }
            ENDCG
        }
    }
}
