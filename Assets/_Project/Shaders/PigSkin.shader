Shader "Svinki/Pig Skin"
{
    Properties
    {
        [MainColor] _BaseColor("Skin", Color) = (.81,.365,.32,1)
        _PatternColor("Markings", Color) = (.085,.037,.024,1)
        _Pattern("Pattern", Float) = 0
        _Tattoo("Tattoo", Float) = 0
        _TattooInk("Tattoo ink", Color) = (.1294,.1686,.1961,1)
        _TattooPlacement("Tattoo placement", Float) = 0
        _HairInk("Integrated hair outline", Float) = 0
        _HairDetail("Sculpted strand accents", Float) = 0
        _Smoothness("Smoothness", Range(0,1)) = .25
        _SkinMatte("Matte skin", Range(0,1)) = 0
        _SnoutSatin("Snout sheen", Range(0,1)) = 0
        _HornDetail("Hoof grooves", Range(0,1)) = 0
        [NoScaleOffset] _PaintedColor("Painted color", 2D) = "white" {}
        [NoScaleOffset] _PaintedRoughness("Painted roughness", 2D) = "white" {}
        [NoScaleOffset] _CoatMotifs("Spot, star and rosette masks", 2D) = "black" {}
        _PaintedReferenceColor("Painted reference tint", Color) = (1,1,1,1)
        _UsePaintedAtlas("Use painted atlas", Float) = 0
        [HideInInspector] _UseCoatMotifs("Use painted spots and stars", Float) = 0
        [HideInInspector] _BallFaceSwatch("Rolled face swatch", Vector) = (0,0,0,0)
        [HideInInspector] _FirstPersonCutoff("First-person head cutoff", Float) = -1
        [HideInInspector] _TrouserHem("Trouser hem", Float) = 0
        [HideInInspector] _TrouserWaist("Trouser waist", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_PaintedColor); SAMPLER(sampler_PaintedColor);
        TEXTURE2D(_PaintedRoughness); SAMPLER(sampler_PaintedRoughness);
        TEXTURE2D(_CoatMotifs); SAMPLER(sampler_CoatMotifs);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _PatternColor;
            half4 _TattooInk;
            half _Pattern;
            half _Tattoo;
            half _TattooPlacement;
            half _HairInk;
            half _HairDetail;
            half _Smoothness;
            half _SkinMatte;
            half _SnoutSatin;
            half _HornDetail;
            half4 _PaintedReferenceColor;
            half _UsePaintedAtlas;
            half _UseCoatMotifs;
            float4 _BallFaceSwatch;
            half _FirstPersonCutoff;
            half _TrouserHem;
            half _TrouserWaist;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            // Bind-pose coordinates survive skinning, so markings never slide on an animated pig.
            float3 restPosition : TEXCOORD3;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float3 restPosition : TEXCOORD2;
            half fog : TEXCOORD3;
            half4 hair : TEXCOORD4;
            float2 paintUV : TEXCOORD5;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings PigVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = position.positionCS;
            output.positionWS = position.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.restPosition = input.restPosition;
            output.hair = input.color;
            output.paintUV = input.uv;
            output.fog = ComputeFogFactor(position.positionCS.z);
            return output;
        }
        float2 CoatUV(float3 p)
        {
            // Project by the bind-pose surface normal, including limbs and the top of the head.
            // 3D spheres used to intersect only occasional patches of the skin.
            float3 n=abs(cross(ddx(p),ddy(p)));
            return n.z>=max(n.x,n.y)?p.xy:n.x>=n.y?p.zy:p.xz;
        }
        float StarDistance(float2 q)
        {
            float sector=1.256637;
            float angle=abs(frac(atan2(q.x,q.y)/sector+.5)-.5)*sector;
            float2 folded=float2(sin(angle),cos(angle))*length(q);
            float2 normal=normalize(float2(.9-.36*cos(.6283185),.36*sin(.6283185)));
            return dot(folded,normal)-.9*normal.y;
        }
        float3 CoatRandom(float2 cell)
        {
            float3 h=frac(float3(cell.x,cell.y,cell.x)*float3(.1031,.1030,.0973));
            h+=dot(h,h.yxz+33.33);
            return frac((h.xxy+h.yzz)*h.zyx);
        }
        half EvenMarkings(float2 q, bool spots)
        {
            float edge = max(length(fwidth(q)), .008);
            float3 seed = CoatRandom(floor(q));
            float2 local = frac(q) - .5 - .14 * (seed.xy - .5);
            float d = spots ? length(local) - lerp(.19,.22,seed.z) : .33 * StarDistance(local / .33);
            return 1 - smoothstep(-edge,edge,d);
        }
        half2 LeopardRosettes(float2 q)
        {
            float edge = max(length(fwidth(q)), .011);
            float2 origin = floor(q);
            half2 pigment = 0;
            [unroll] for (int y = -1; y <= 1; y++)
            [unroll] for (int x = -1; x <= 1; x++)
            {
                float2 cell = origin + float2(x,y);
                float3 seed = CoatRandom(cell);
                float3 variation = CoatRandom(cell + float2(13.71,21.13));
                float2 local = q - cell - lerp(.21,.79,seed.xy);
                float turn = variation.x * 6.2831853;
                local = mul(float2x2(cos(turn),-sin(turn),sin(turn),cos(turn)),local);
                local.x *= lerp(.77,1.42,variation.y);
                float angle = atan2(local.y,local.x);
                float radius = length(local);
                float size = lerp(.162,.330,seed.z);
                float border = size*(1+.15*cos(3*angle+variation.z*5)+.073*sin(5*angle+seed.x*6));
                float ring = 1-smoothstep(size*.24-edge,size*.24+edge,abs(radius-border));
                float opening = cos(angle+seed.y*6.2831853)+.09*sin(3*angle+seed.x*6);
                float outline = ring*(1-smoothstep(.57,.98,opening)*step(.28,variation.x));
                float core = 1-smoothstep(border*.83-edge,border*.83+edge,radius);
                if (variation.z < .16)
                {
                    outline = 1-smoothstep(size*.61-edge,size*.61+edge,radius);
                    core = 0;
                }
                pigment = max(pigment,half2(outline,core)*step(.15,seed.y));
            }
            return pigment;
        }
        half Markings(float3 p, float2 paintUV)
        {
            if (_Pattern < .5) return 0;
            bool spots = _Pattern < 1.5;
            bool stars = _Pattern >= 4.5;
            bool leopard = _Pattern >= 2.5 && _Pattern < 3.5;
            if (_UseCoatMotifs > .5 && (spots || stars || leopard))
            {
                half3 motifs = SAMPLE_TEXTURE2D(_CoatMotifs, sampler_CoatMotifs, paintUV).rgb;
                return spots ? motifs.r : stars ? motifs.g : motifs.b;
            }
            if (spots || stars) return EvenMarkings(CoatUV(p) * 6.1, spots);
            float2 q=CoatUV(p)*8;
            if (_Pattern < 2.5)
            {
                float stripe=sin(p.y*32+p.x*9+p.z*5);float edge=max(fwidth(stripe),.04);
                return smoothstep(.15-edge,.15+edge,stripe);
            }
            if (_Pattern < 3.5) return 0;
            if (_Pattern < 4.5)
            {
                return fmod(abs(floor(q.x)+floor(q.y)),2);
            }
            return 0;
        }
        float TriangleDistance(float2 q, float2 a, float2 b, float2 c)
        {
            float2 ab=b-a, bc=c-b, ca=a-c;
            float2 pa=q-a, pb=q-b, pc=q-c;
            float2 ea=pa-ab*saturate(dot(pa,ab)/dot(ab,ab));
            float2 eb=pb-bc*saturate(dot(pb,bc)/dot(bc,bc));
            float2 ec=pc-ca*saturate(dot(pc,ca)/dot(ca,ca));
            float s1=ab.x*pa.y-ab.y*pa.x, s2=bc.x*pb.y-bc.y*pb.x, s3=ca.x*pc.y-ca.y*pc.x;
            float inside=(min(s1,min(s2,s3))>=0 || max(s1,max(s2,s3))<=0) ? -1 : 1;
            return sqrt(min(dot(ea,ea),min(dot(eb,eb),dot(ec,ec))))*inside;
        }
        float CapsuleDistance(float2 p, float2 a, float2 b, float radius)
        {
            float2 ab = b - a;
            return length(p - a - ab * saturate(dot(p-a,ab) / dot(ab,ab))) - radius;
        }
        float EllipseDistance(float2 q, float2 center, float2 radii)
        {
            return (length((q-center) / radii) - 1) * min(radii.x,radii.y);
        }
        float DogDistance(float2 q)
        {
            float2 side = float2(abs(q.x),q.y);
            float head = EllipseDistance(q,float2(0,.075),float2(.55,.618));
            float jaw = EllipseDistance(q,float2(0,-.262),float2(.482,.393));
            float ear = CapsuleDistance(side,float2(.405,.41),float2(.641,-.286),.194);
            float silhouette = min(min(head,jaw),ear);
            float eye = length(side-float2(.225,.196)) - .084;
            float muzzle = EllipseDistance(q,float2(0,-.263),float2(.319,.209));
            silhouette = max(silhouette,-min(eye,muzzle));
            float nose = TriangleDistance(q,float2(-.125,-.193),float2(.125,-.193),float2(0,-.318));
            float smile = CapsuleDistance(side,float2(.005,-.322),float2(.116,-.354),.022);
            return min(silhouette,min(nose,smile));
        }
        float TreeDistance(float2 q)
        {
            float crown = length(q-float2(-.04,.38)) - .408;
            crown = min(crown,length(q-float2(-.349,.184))-.319);
            crown = min(crown,length(q-float2(.332,.201))-.328);
            crown = min(crown,length(q-float2(.266,.464))-.286);
            float trunk = TriangleDistance(q,float2(-.138,-.758),float2(.156,-.758),float2(.015,.424));
            float fork = CapsuleDistance(q,float2(-.035,-.30),float2(-.321,.192),.054);
            fork = min(fork,CapsuleDistance(q,float2(.042,-.298),float2(.304,.122),.066));
            return min(crown,min(trunk,fork));
        }
        float DaggerDistance(float2 q)
        {
            q = mul(float2x2(.936,.352,-.352,.936),q);
            float blade = TriangleDistance(q,float2(-.183,-.214),float2(.183,-.214),float2(0,.817));
            float fuller = CapsuleDistance(q,float2(0,-.131),float2(0,.445),.029);
            blade = max(blade,-fuller);
            float guard = CapsuleDistance(float2(abs(q.x),q.y),float2(0,-.254),float2(.311,-.191),.063);
            float grip = CapsuleDistance(q,float2(0,-.29),float2(0,-.683),.074);
            float pommel = EllipseDistance(q,float2(0,-.733),float2(.115,.076));
            return min(min(blade,guard),min(grip,pommel));
        }
        half Tattoo(float3 p)
        {
            if (_Tattoo < .5) return 0;
            float2 q;float mask;
            if(_TattooPlacement<.5)
            {
                q=_UsePaintedAtlas>.5 ? float2(p.x-.667,p.y-.966)/.071 : float2(p.x-.425,p.y-.87)/.095;
                mask=_UsePaintedAtlas>.5 ? smoothstep(.54,.60,p.x)*smoothstep(.08,.14,p.z) :
                    smoothstep(.34,.38,p.x)*smoothstep(.015,.065,p.z);
            }
            else if(_TattooPlacement<1.5)
            {
                q=float2(p.x+.18,p.y-1.08)/.13;
                mask=(1-smoothstep(-.14,-.05,p.z))*(1-smoothstep(-.02,.02,p.x));
            }
            else if(_TattooPlacement<2.5)
            {
                q=_UsePaintedAtlas>.5 ? float2(p.x-.298,p.y-.151)/.050 : float2(p.x-.177,p.y-.29)/.085;
                mask=(1-smoothstep(.43,.49,p.y))*smoothstep(.01,.055,p.z);
            }
            else
            {
                q=float2(p.x,p.y-.96)/.20;
                mask=1-smoothstep(-.14,-.05,p.z);
            }
            float d=1;
            if (_Tattoo < 1.5)
            {
                float lobes=min(length(q-float2(-.32,.26)),length(q-float2(.32,.26)))-.44;
                float tip=TriangleDistance(q,float2(-.72,.25),float2(.72,.25),float2(0,-.78));
                d=min(lobes,tip);
            }
            else if (_Tattoo < 2.5)
            {
                d=StarDistance(q);
            }
            else if (_Tattoo < 3.5)
            {
                d=DogDistance(q);
            }
            else if (_Tattoo < 4.5)
            {
                d=TreeDistance(q);
            }
            else
            {
                d=DaggerDistance(q);
            }
            float edge=max(fwidth(d),.012);
            return (1-smoothstep(-edge,edge,d))*mask;
        }
        void ClipCoveredSkin(float3 restPosition)
        {
            if (_FirstPersonCutoff > 0) clip(_FirstPersonCutoff - restPosition.y);
            if (_TrouserWaist > _TrouserHem)
                clip(max(_TrouserHem-restPosition.y,restPosition.y-_TrouserWaist));
        }
        half BuzzGrain(float3 restPosition)
        {
            float3 samplePosition = restPosition * 186.0;
            float visible = 1 - smoothstep(.44, 1.38, length(fwidth(samplePosition)));
            float3 cell = frac(floor(samplePosition) * float3(.1031, .11369, .13787));
            cell += dot(cell, cell.yzx + 33.33);
            return (frac((cell.x + cell.y) * cell.z) - .5) * visible;
        }
        half StrandGrain(float2 flowUV)
        {
            float across = flowUV.y;
            float bend = .19 * sin(flowUV.x * 9.0 + across * 31.4159);
            float fine = 132.0 * across + bend;
            float broad = 61.0 * across - bend * .62;
            return .61 * sin(6.2831853 * fine) * (1 - smoothstep(.38, 1.04, fwidth(fine)))
                 + .39 * sin(6.2831853 * broad) * (1 - smoothstep(.38, 1.04, fwidth(broad)));
        }
        half3 GroomSheen(Varyings input, InputData lighting, half3 pigment)
        {
            // The second UV coordinate runs across the strands. Its derivative
            // gives a direction on the deformed surface, even on skinned tips.
            float across = input.paintUV.y;
            float3 tangent = ddx(input.positionWS) * ddy(across) - ddy(input.positionWS) * ddx(across);
            tangent -= lighting.normalWS * dot(tangent, lighting.normalWS);
            float tangentSq = dot(tangent, tangent);
            if (tangentSq < 1e-16) return 0;
            tangent *= rsqrt(tangentSq);
            Light key = GetMainLight(lighting.shadowCoord);
            half3 h = SafeNormalize(key.direction + lighting.viewDirectionWS);
            half parallel = dot(tangent, h);
            half streak = pow(saturate(1 - parallel * parallel), lerp(5, 23, input.hair.z));
            half facing = smoothstep(.18, .77, dot(lighting.normalWS, h)) *
                saturate(dot(lighting.normalWS, key.direction));
            half3 sheen = lerp(half3(.72,.74,.77), sqrt(saturate(pigment)), .40);
            return sheen * key.color * (streak * facing * input.hair.w * .115 *
                key.distanceAttenuation * key.shadowAttenuation);
        }
        half HornGrooves(float3 rest)
        {
            float foot = 1 - step(.3, rest.y);
            float across = lerp(rest.z*288 + 1.1*sin(19*rest.x + 23*rest.y),
                rest.x*265 + 1.3*sin(16*rest.z + 27*rest.y), foot);
            float striae = .5 + .5*cos(across + .135*sin(across*.29));
            return smoothstep(.64,.97,striae) * (1-smoothstep(.7,3.0,fwidth(across)));
        }

        half3 GrainNormal(float3 surfacePoint, half3 normal, float relief)
        {
            float3 surfaceX = ddx(surfacePoint), surfaceY = ddy(surfacePoint);
            float3 x = cross(surfaceY, normal);
            float3 y = cross(normal, surfaceX);
            float area = dot(surfaceX, x);
            float3 gradient = (x*ddx(relief) + y*ddy(relief))*sign(area);
            return normalize(max(abs(area),1e-10)*normal-gradient);
        }

        half4 PigFragment(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            ClipCoveredSkin(input.restPosition);
            InputData lighting = (InputData)0;
            lighting.positionWS = input.positionWS;
            lighting.positionCS = input.positionCS;
            lighting.normalWS = NormalizeNormalPerPixel(input.normalWS);
            half horn = 0;
            if (_HornDetail > .001)
            {
                horn = HornGrooves(input.restPosition) * _HornDetail;
                lighting.normalWS = GrainNormal(input.positionWS, lighting.normalWS, -.00062 * horn);
            }
            lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            lighting.bakedGI = SampleSH(lighting.normalWS);
            lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            lighting.shadowMask = half4(1,1,1,1);
            lighting.vertexLighting = VertexLighting(input.positionWS, lighting.normalWS);
            SurfaceData surface = (SurfaceData)0;
            half3 skinColor = _BaseColor.rgb;
            half paintValue = 1;
            surface.smoothness = _Smoothness;
            if (_UsePaintedAtlas > .5)
            {
                half3 paint = SAMPLE_TEXTURE2D(_PaintedColor, sampler_PaintedColor, input.paintUV).rgb;
                half roughness = SAMPLE_TEXTURE2D(_PaintedRoughness, sampler_PaintedRoughness, input.paintUV).r;
                if (_BallFaceSwatch.z > .5)
                {
                    half3 basePaint = SAMPLE_TEXTURE2D(_PaintedColor, sampler_PaintedColor, _BallFaceSwatch.xy).rgb;
                    half baseRoughness = SAMPLE_TEXTURE2D(_PaintedRoughness, sampler_PaintedRoughness, _BallFaceSwatch.xy).r;
                    paint = lerp(basePaint, paint, input.hair.a);
                    roughness = lerp(baseRoughness, roughness, input.hair.a);
                }
                skinColor = saturate(paint * _BaseColor.rgb / max(_PaintedReferenceColor.rgb, .04));
                surface.smoothness = 1 - roughness;
                paintValue = dot(paint, half3(.2126,.7152,.0722));
            }
            surface.smoothness *= lerp(1,.62,_SkinMatte);
            half nosePad = smoothstep(.045,.175,paintValue) * _SnoutSatin;
            surface.smoothness = lerp(surface.smoothness,.60,nosePad*.74);
            surface.smoothness = saturate(surface.smoothness - .14*horn);
            surface.albedo = lerp(skinColor*(1-.18*horn), _PatternColor.rgb, Markings(input.restPosition,input.paintUV));
            if (_UseCoatMotifs < .5 && _Pattern >= 2.5 && _Pattern < 3.5)
            {
                float3 p = input.restPosition*5.8;
                float3 axis = abs(normalize(cross(ddx(p),ddy(p)) + float3(1e-8,0,0)));
                float3 blend = pow(axis,5);
                blend /= max(dot(blend,float3(1,1,1)),.0001);
                half2 spots = LeopardRosettes(p.zy)*blend.x + LeopardRosettes(p.xz)*blend.y
                    + LeopardRosettes(p.xy)*blend.z;
                half3 center = lerp(skinColor, _PatternColor.rgb, .46);
                surface.albedo = lerp(surface.albedo,center,spots.y*.92);
                surface.albedo = lerp(surface.albedo,_PatternColor.rgb*.76,spots.x*.95);
            }
            surface.albedo = lerp(surface.albedo, _TattooInk.rgb, Tattoo(input.restPosition));
            surface.albedo *= lerp(1,lerp(.63,1.28,input.hair.y),_HairDetail);
            surface.smoothness = saturate(surface.smoothness + _HairDetail * .24 * (input.hair.y-.44));
            bool groom = _HairDetail > .5 && _HairInk < .5 && input.hair.w < .99;
            if (groom)
            {
                half fiber = StrandGrain(input.paintUV);
                half rootShade = smoothstep(.12,.77,input.hair.x);
                surface.albedo *= lerp(1,.52,rootShade) * (1 + fiber * .073);
                surface.smoothness = saturate(lerp(.13,.48,input.hair.z) + .085 * (input.hair.y-.46)
                    + .039 * fiber - .08 * rootShade);
            }
            else if (_HairInk > .5 && _HairDetail > .5)
            {
                half grain = BuzzGrain(input.restPosition);
                half3 cropped = saturate(surface.albedo * half3(1.19,1.11,1.04) + half3(.073,.035,.014));
                half3 center = saturate(cropped * half3(1.32,.92,.72) + half3(.044,.018,.004));
                half fade = input.hair.w < .99 ? input.hair.w : 0;
                surface.albedo = lerp(cropped, center, input.hair.z) * (1 + grain * lerp(.32,.13,fade));
                surface.smoothness = saturate(surface.smoothness * lerp(.61,.43,fade) + grain * .16);
            }
            surface.albedo = lerp(surface.albedo, half3(.012,.010,.009), _HairInk*smoothstep(.15,.85,input.hair.x));
            surface.alpha = 1;
            surface.normalTS = half3(0,0,1);
            surface.occlusion = 1;
            half4 color = UniversalFragmentPBR(lighting, surface);
            if (groom) color.rgb += GroomSheen(input, lighting, surface.albedo);
            color.rgb = MixFog(color.rgb, input.fog);
            return color;
        }
        half4 DepthFragment(Varyings input) : SV_Target { ClipCoveredSkin(input.restPosition); return 0; }
        half4 NormalsFragment(Varyings input) : SV_Target
        {
            ClipCoveredSkin(input.restPosition);
            return half4(NormalizeNormalPerPixel(input.normalWS), 0);
        }
        float3 _LightDirection;
        float3 _LightPosition;
        Varyings ShadowVertex(Attributes input)
        {
            Varyings output = PigVertex(input);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition - output.positionWS);
            #else
                float3 direction = _LightDirection;
            #endif
            output.positionCS = ApplyShadowClamping(TransformWorldToHClip(
                ApplyShadowBias(output.positionWS, output.normalWS, direction)));
            return output;
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PigVertex
            #pragma fragment PigFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PigVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PigVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
