Shader "Svinki/Carry Beam"
{
    Properties
    {
        [HDR] _Tint("Colour", Color) = (.55,1.6,1.35,1)
        _Core("Core width", Range(.02,.6)) = .22
        _Flow("Flow speed", Float) = 2.2
        _Beads("Beads per metre", Float) = 3.5
        _Strain("Strain", Range(0,1)) = 0
        _Length("Length", Float) = 1
        _Glow("Glow", Range(0,1)) = 1
        _NearFade("Fades towards the camera between", Vector) = (.25,.5,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" "IgnoreProjector"="True" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Core;
                float _Flow;
                float _Beads;
                half _Strain;
                float _Length;
                half _Glow;
                float4 _NearFade;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float away : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.away = distance(TransformObjectToWorld(input.positionOS.xyz), _WorldSpaceCameraPos);
                return output;
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half across = abs(input.uv.y * 2 - 1);
                half halo = pow(saturate(1 - across), 2.2);
                half core = 1 - smoothstep(_Core * .55, _Core, across);
                float travel = input.uv.x * _Length * _Beads - _Time.y * _Flow * (1 + _Strain * 2);
                half bead = .5 + .5 * sin(travel * 6.2832);
                bead = bead * bead;
                half flicker = 1 - _Strain * _Strain * .35 * (.5 + .5 * sin(_Time.y * 41 + input.uv.x * 9));
                half ends = smoothstep(0, .06, input.uv.x) * (1 - smoothstep(.93, 1, input.uv.x)) * smoothstep(_NearFade.x, _NearFade.y, input.away);
                half3 colour = _Tint.rgb * halo * (.55 + .45 * bead) + lerp(_Tint.rgb, half3(1,1,1), .72) * core * (.85 + .5 * bead);
                half alpha = saturate(halo * .28 + core * .75) * _Tint.a;
                half fade = flicker * ends * _Glow;
                return half4(colour * fade, alpha * fade);
            }
            ENDHLSL
        }
    }
}
