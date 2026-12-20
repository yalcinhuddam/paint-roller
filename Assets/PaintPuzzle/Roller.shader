Shader "PaintPuzzle/Roller"
{
    Properties {
        _Enamel ("Enamel", Color) = (0.04, 0.8, 0.78, 1)
        _Contour ("Cutter outline", Float) = 0
        _Opacity ("Opacity", Range(0,1)) = 1
        _SpongePaint ("Sponge paint", Color) = (0.04,0.8,0.78,1)
        [HideInInspector] _Roll ("Roll angle", Float) = 0
        [HideInInspector] _SpongePress ("Sponge pressure", Float) = 0
        [HideInInspector] _BrushDirection ("Brush direction", Float) = 0
        [HideInInspector] _Sleeve ("Sleeve dimensions", Vector) = (-8, 8.3, 15, 11.8)
        [HideInInspector] _Frozen ("Frozen", Float) = 0
        [HideInInspector] _Velvet ("Velvet surface", 2D) = "white" {}
    }
    SubShader {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        CGINCLUDE
            #include "UnityCG.cginc"

            half3 _Enamel, _SpongePaint;
            float _Roll, _SpongePress, _BrushDirection, _Frozen;
            sampler2D _Velvet;
            float4 _Sleeve; // axis Z, collar radius, pile radius, groove radius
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
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                float2 surface : TEXCOORD1;
                float3 local : TEXCOORD2;
                float3 toEye : TEXCOORD3;
                half3 color : COLOR;
                half4 axle : TEXCOORD4;
            };
            Varyings vert(Input v)
            {
                Varyings o;
                o.local = v.vertex.xyz;
                o.surface = v.surface;
                o.axle = 0;
                // Keep the enamel drop upright as the arm swings around the board.
                if (v.surface.y < 0 && v.surface.y > -.5)
                {
                    float2 axis = UnityObjectToWorldDir(float3(1,0,0)).xz;
                    float2x2 turn = float2x2(-axis.y, axis.x, -axis.x, -axis.y);
                    float2 center = float2(v.surface.x, 0);
                    v.vertex.xy = center + mul(turn, v.vertex.xy - center);
                    v.normal.xy = mul(turn, v.normal.xy);
                    o.local = v.vertex.xyz;
                    o.surface.x = 1;
                }
                else if (v.surface.y < -.5)
                {
                    // Sample the same tile for shape and finish. Scroll by the
                    // signed roll angle so a rebound retraces the paint groove.
                    float2 uv = float2(v.surface.x, -1 - v.surface.y - _Roll / (2 * UNITY_PI));
                    o.surface = uv;
                    o.axle.xyz = UnityObjectToWorldNormal(float3(1,0,0)).xzy * half3(1,1,-1);
                    o.axle.w = 1;
                    float4 relief = tex2Dlod(_Velvet, float4(uv,0,0));
                    float axis = _Sleeve.x;
                    float2 offset = v.vertex.yz - float2(0, axis);
                    float radius = length(offset);
                    float shoulder = saturate((radius - _Sleeve.y) / (_Sleeve.z - _Sleeve.y));
                    float inset = (_Sleeve.z - _Sleeve.w) * (1 - relief.g) + .40 * (.51 - relief.r);
                    float compressed = min(radius, 10.9);
                    offset *= lerp(radius - shoulder * inset, compressed, _Frozen) / radius;
                    float contact = smoothstep(3.5, _Sleeve.z, offset.y) * shoulder;
                    offset.y -= contact * (1.5 + 1.7 * _SpongePress);
                    offset.x *= 1 + contact * .09;
                    offset.x += contact * _BrushDirection * 1.15;
                    v.vertex.yz = offset + float2(0, axis);
                }
                o.position = v.color.a > .5 ? UnityObjectToClipPos(v.vertex) : float4(0,0,0,1);
                o.normal = UnityObjectToWorldNormal(v.normal).xzy * half3(1,1,-1);
                o.toEye = UNITY_MATRIX_V[2].xzy * half3(1,1,-1);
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
                if (i.axle.w > .5)
                {
                    float2 uv = i.surface;
                    half4 tile = tex2D(_Velvet, uv);
                    half wet = tile.a;
                    half slope = tile.b * 2 - 1;
                    half3 across = i.axle.xyz - .51 * cross(i.axle.xyz, n);
                    half3 fiberNormal = normalize(n - across * slope * .64);
                    half lightOnPile = saturate(dot(fiberNormal, light));
                    half facing = saturate(dot(n, view));
                    half velvetRim = pow(1 - facing, 2);
                    half nap = tex2Dbias(_Velvet, float4(uv, 0, -1.15)).r - .51;
                    // Break up only the fabric silhouette with the short pile.
                    clip(facing + wet + .025 + nap * .65);
                    half shade = (.24 + .86 * lightOnPile) * (.66 + .34 * facing);
                    half occlusion = smoothstep(.27, .78, tile.g);
                    half3 cloth = _SpongePaint * shade * lerp(.22, 1.09, occlusion);
                    half3 fuzz = lerp(_SpongePaint, half3(1,1,1), .35);
                    cloth += fuzz * (.105 * lightOnPile + .39 * velvetRim) * occlusion;
                    cloth *= 1 + nap * .86;
                    // A narrow moving highlight follows the curved liquid surface.
                    half glint = saturate(dot(fiberNormal, h));
                    half strip = 1 - smoothstep(.01, .09, abs(dot(fiberNormal, view) - .87));
                    half gleam = 1.25 * pow(glint, 85) + .16 * pow(glint, 12) + .48 * strip * lightOnPile;
                    half3 ink = _SpongePaint * (.14 + .34 * lightOnPile);
                    ink += lerp(_SpongePaint, half3(1,1,1), .78) * gleam;
                    return half4(lerp(cloth, ink, wet), _Opacity);
                }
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
                if (i.surface.y < 0)
                    base += .82 * pow(saturate(dot(n, h)), 145);
                return half4(base, _Opacity);
            }
            ENDCG
        }
    }
}
