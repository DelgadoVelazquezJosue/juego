// The game's own sky (2026-11-16, replaces Unity's Skybox/Procedural): a dawn gradient, a sun with its halo, two
// layers of slowly drifting clouds lit by the sun, distant mountains on the horizon and a haze of the fog's color so the
// scenery never ends against a hard line. _SkyTint (0.5 is neutral) and _Exposure keep the names of the procedural sky,
// so EnvironmentDirector and every EnvironmentState still tint it; _CloudCover comes from the state too. Its brightness
// follows the main light (a weak night sun gives a dark sky). No textures: the noise is computed.
// Cost (2026-11-29): the light's constants are worked out per vertex, and the mountains' noise (12 of the 20 noise calls)
// runs only in the band near the horizon where a peak can be.
Shader "WarriorWoke/Cielo"
{
    Properties
    {
        _SkyTint ("Tinte (0.5 neutro)", Color) = (0.55, 0.56, 0.58, 1)
        _Exposure ("Exposición", Range(0, 4)) = 1.15
        _ZenithColor ("Cénit", Color) = (0.20, 0.34, 0.58, 1)
        _MidColor ("Cielo medio", Color) = (0.62, 0.74, 0.86, 1)
        _HorizonColor ("Horizonte", Color) = (0.86, 0.72, 0.55, 1)
        _GroundColor ("Bajo el horizonte", Color) = (0.04, 0.05, 0.05, 1)
        _SunSize ("Tamaño del sol (rad)", Range(0.005, 0.2)) = 0.035
        _SunHalo ("Halo del sol", Range(0, 2)) = 0.6
        _CloudCover ("Nubosidad", Range(0, 1)) = 0.45
        _CloudScale ("Escala de las nubes", Range(0.2, 6)) = 1.4
        _CloudSpeed ("Velocidad de las nubes", Range(0, 0.1)) = 0.006
        _HazeHeight ("Altura de la bruma", Range(0.01, 0.5)) = 0.12
        _MountainHeight ("Altura de las montañas", Range(0, 0.2)) = 0.055
        _MountainColor ("Montañas", Color) = (0.30, 0.36, 0.44, 1)
        _RangeHeight ("Altura de la cordillera", Range(0, 0.35)) = 0.26
        _RangeAzimuth ("Rumbo de la cordillera (rad, 0 = norte, +z)", Range(-3.1416, 3.1416)) = 0
        _RangeWidth ("Anchura de la cordillera (rad)", Range(0.1, 3.1416)) = 1.1
        _SnowLine ("Línea de nieve (fracción de la altura)", Range(0, 1)) = 0.72
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _SkyTint, _ZenithColor, _MidColor, _HorizonColor, _GroundColor, _MountainColor;
            half _Exposure, _SunSize, _SunHalo, _CloudCover, _CloudScale, _CloudSpeed, _HazeHeight, _MountainHeight;
            half _RangeHeight, _RangeAzimuth, _RangeWidth, _SnowLine;
            // The main light: URP sets _MainLightPosition/_MainLightColor, the built-in pipeline _WorldSpaceLightPos0
            float4 _MainLightPosition;
            half4 _MainLightColor;

            struct appdata { float4 vertex : POSITION; };

            // What is the same for the whole sky (the sun, the daylight, the tint) is worked out once per vertex and
            // passed on unchanged, instead of again in every pixel
            struct v2f
            {
                float4 pos     : SV_POSITION;
                float3 dir     : TEXCOORD0;
                float3 sunDir  : TEXCOORD1;
                half4  sunTint : TEXCOORD2; // rgb: the sun's hue at full brightness; a: daylight (a weak sun, a dark sky)
                half3  tint    : TEXCOORD3;
            };

            // The light and the colors every layer of one pixel reads
            struct SkyLight
            {
                float3 sunDir;
                half3  sunTint;
                half   daylight;
                half3  tint;
                half3  fogCol;
                float  cosSun;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                o.sunDir = _MainLightPosition.w == 0.0 && dot(_MainLightPosition.xyz, _MainLightPosition.xyz) > 0.0
                    ? normalize(_MainLightPosition.xyz) : normalize(_WorldSpaceLightPos0.xyz + float3(0, 1e-4, 0));
                half3 sunCol = dot(_MainLightColor.rgb, _MainLightColor.rgb) > 0.0 ? _MainLightColor.rgb : half3(1, 0.9, 0.75);
                half sunLum = dot(sunCol, half3(0.299, 0.587, 0.114));
                half3 sunTint = sunCol / max(max(sunCol.r, max(sunCol.g, sunCol.b)), 1e-3);
                o.sunTint = half4(sunTint, lerp(0.12, 1.0, saturate(sunLum)));
                o.tint = LinearToGammaSpace(_SkyTint.rgb) * 2.0; // the project is linear: 0.5 as typed is neutral
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += a * noise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v;
            }

            // Sharp crests: noise folded on itself, its creases up (peaks instead of rounded hills)
            float ridged(float2 p)
            {
                float v = 0.0, a = 0.55;
                for (int k = 0; k < 4; k++)
                {
                    float n = 1.0 - abs(noise(p) * 2.0 - 1.0);
                    v += a * n * n;
                    p = p * 2.1 + 7.3;
                    a *= 0.45;
                }
                return v;
            }

            // The gradient: warmer on the sun's side of the horizon
            half3 Gradient(float y, SkyLight L)
            {
                float up = saturate(y);
                half3 horizon = lerp(_HorizonColor.rgb, _HorizonColor.rgb * L.sunTint * 1.15, saturate(L.cosSun * 0.5 + 0.5));
                half3 col = lerp(horizon, _MidColor.rgb, smoothstep(0.0, 0.25, up));
                col = lerp(col, _ZenithColor.rgb, smoothstep(0.2, 0.9, up));
                return col * L.tint * L.daylight;
            }

            // Clouds, projected on a dome; two layers drifting with the wind. Returns their coverage (it hides the sun's disc).
            float Clouds(float3 dir, SkyLight L, inout half3 col)
            {
                if (dir.y <= 0.0) return 0.0;
                float2 p = dir.xz / (dir.y + 0.12) * _CloudScale;
                float t = _Time.y * _CloudSpeed;
                float n = fbm(p * 0.55 + float2(t, t * 0.4)) * 0.7 + fbm(p * 1.6 - float2(t * 1.6, 0.0)) * 0.3;
                float edge = 1.0 - _CloudCover;
                float cloud = smoothstep(edge - 0.1, edge + 0.22, n) * smoothstep(0.0, 0.16, dir.y);
                // Lit by the sun (its color, whiter on its side), shaded with the fog's color where they are thick
                half rim = pow(saturate(L.cosSun), 6.0);
                half3 lit = lerp(half3(1, 1, 1), L.sunTint, 0.35) * L.daylight * (0.9 + rim * 0.35);
                half3 shade = lerp(L.fogCol, col, 0.3) * 0.8;
                half3 cloudCol = lerp(lit, shade, smoothstep(edge + 0.05, edge + 0.4, n));
                col = lerp(col, cloudCol, cloud * 0.92);
                return cloud;
            }

            // Distant mountains on the horizon: two low ranges (sampled on a circle: no seam behind) and the high range
            // (2026-11-17, "montañas al fondo" of the level-1 brief): far mountains with sharp peaks, highest toward
            // _RangeAzimuth (north, where level 1 ends on a mountain) and fading to the low ranges around it, tall enough to
            // show over the forest; bluer and paler than the near ranges (they are farther), snow on the peaks, and their sun
            // side a little lit. Returns 1 on the high range (the haze covers it by half).
            float Mountains(float3 dir, SkyLight L, inout half3 col)
            {
                float y = dir.y;
                // Their noise is most of the sky's cost, so it runs only in the band where a peak can be: under the highest
                // one (fbm and ridged stay below 1, so no peak reaches its height property) and above the depth where the
                // ground covers everything (Ground is full at y = -1/12)
                if (y >= max(_MountainHeight, _RangeHeight) || y <= -1.0 / 12.0) return 0.0;

                float az = atan2(dir.x, dir.z);
                float2 ring = float2(cos(az), sin(az));
                float far = _MountainHeight * (0.35 + 0.65 * fbm(ring * 2.6 + 3.0));
                float nearRange = _MountainHeight * 0.55 * (0.25 + 0.75 * fbm(ring * 5.2 + 11.0));
                if (y < far) col = lerp(_MountainColor.rgb * L.tint * L.daylight, L.fogCol, 0.55);
                if (y < nearRange) col = lerp(_MountainColor.rgb * L.tint * L.daylight * 0.7, L.fogCol, 0.35);

                // The low ranges are nearer: they stand in front of the high one
                if (y <= max(far, nearRange) || y >= _RangeHeight) return 0.0;
                float off = abs(atan2(sin(az - _RangeAzimuth), cos(az - _RangeAzimuth)));
                float spread = exp(-(off * off) / (_RangeWidth * _RangeWidth));
                float range = _RangeHeight * spread * (0.3 + 0.7 * ridged(ring * 3.4 + 41.0));
                if (y >= range) return 0.0;

                half3 rock = lerp(_MountainColor.rgb * L.tint * L.daylight * 1.1, L.fogCol, 0.3);
                half3 snow = lerp(half3(0.92, 0.94, 0.98) * L.daylight * lerp(half3(1, 1, 1), L.sunTint, 0.3), L.fogCol, 0.3);
                float snowy = smoothstep(_SnowLine - 0.04, _SnowLine + 0.04, y / max(_RangeHeight * spread, 1e-4)) * step(0.5 * _RangeHeight, range);
                half3 rangeCol = lerp(rock, snow, snowy * 0.85);
                rangeCol *= 1.0 + 0.18 * saturate(dot(normalize(float2(dir.x, dir.z)), normalize(L.sunDir.xz + 1e-4)));
                // Its lower slopes melt into the haze, so the near ranges stand in front of it
                col = lerp(rangeCol, col, saturate(1.0 - y / max(range, 1e-4)) * 0.5);
                return 1.0;
            }

            // Below the horizon: the fog's color fading into the ground's
            half3 Ground(float y, SkyLight L, half3 col)
            {
                if (y >= 0.0) return col;
                return lerp(col, lerp(L.fogCol, _GroundColor.rgb * L.daylight, saturate(-y * 5.0)), saturate(-y * 12.0));
            }

            // The sun: its disc (hidden by thick clouds) and its halo
            half3 Sun(float y, float cloud, SkyLight L)
            {
                float d = 1.0 - L.cosSun;
                float r = _SunSize * _SunSize * 0.5;
                half disc = smoothstep(r * 1.4, r * 0.7, d) * (1.0 - cloud * 0.85) * step(0.0, y + 0.02);
                half halo = (pow(saturate(L.cosSun), 400.0) * 0.6 + pow(saturate(L.cosSun), 24.0) * 0.18) * _SunHalo;
                return L.sunTint * L.daylight * (disc * 6.0 + halo);
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = dir.y;

                SkyLight L;
                L.sunDir = i.sunDir;
                L.sunTint = i.sunTint.rgb;
                L.daylight = i.sunTint.a;
                L.tint = i.tint;
                L.fogCol = unity_FogColor.rgb;
                L.cosSun = dot(dir, L.sunDir);

                half3 col = Gradient(y, L);
                float cloud = Clouds(dir, L, col);
                float onRange = Mountains(dir, L, col);
                col = Ground(y, L, col);

                // The haze: the fog's color low on the sky, so the scenery melts into it (half on the high range)
                col = lerp(col, L.fogCol, saturate(exp(-max(y, 0.0) / _HazeHeight)) * 0.8 * (1.0 - 0.5 * onRange));
                col *= _Exposure;
                col += Sun(y, cloud, L);
                return half4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
