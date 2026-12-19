Shader "Generation/Pixel Lit"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0
        _RevealRange("Reveal range (0 = always visible; else light above ambient needed for full opacity)", Float) = 0

        // Legacy properties. They're here so that materials using this shader can gracefully fallback to the legacy sprite shader.
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment LitFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color        : COLOR;
                float2 worldXY     : TEXCOORD7;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _RevealRange;
            CBUFFER_END

            Varyings LitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.worldXY = TransformObjectToWorld(input.positionOS).xy;

                return o;
            }

            // Set globally by DungeonLighting.
float _ActorAmbient;
float _LightPixelsPerUnit;
float _LightSteps;
float4 _LightPixelOrigin;

float _PixelTorchEnabled;
float _TorchRadius;
float _TorchIntensity;
float4 _TorchColor;

half4 LitFragment(Varyings input) : SV_Target
{
    // Use normal scene lighting when there is no dungeon torch.
    if (_PixelTorchEnabled < 0.5)
        return CommonLitFragment(input, input.color);

    half4 sprite = input.color
        * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

    if (sprite.a <= 0)
        discard;

// World-space grid for stable wall shadows.
    float2 snappedWorld = input.worldXY;

// Torch-relative grid for consistent light rings.
    float2 relative = input.worldXY - _LightPixelOrigin.xy;

    if (_LightPixelsPerUnit > 0)
    {
        float ppu = _LightPixelsPerUnit;

        snappedWorld = (floor(snappedWorld * ppu) + 0.5) / ppu;

        relative = (floor(relative * ppu) + 0.5) / ppu;
    }

    // Calculate the rings directly from distance.
    float radius = max(_TorchRadius, 0.001);
    float innerRadius = radius * 0.25;
    float distanceFromTorch = length(relative);

    float falloff = saturate(
        (radius - distanceFromTorch) / (radius - innerRadius));

    float strength = falloff * _TorchIntensity * _TorchColor.a;

    // Quantize BEFORE applying the sampled shadow.
    if (_LightSteps > 0)
    {
        strength = floor(strength * _LightSteps + 0.5)
            / _LightSteps;
    }

    // Blend style 1 contains the white shadow-visibility light.
    float visibility = 0;

#if USE_SHAPE_LIGHT_TYPE_1
    float3 samplePosition = float3(snappedWorld, _LightPixelOrigin.z);

    float4 clip = TransformWorldToHClip(samplePosition);
    float2 lightUV = ComputeScreenPos(clip / clip.w).xy;

    float mask = SAMPLE_TEXTURE2D(
        _ShapeLightTexture1,
        sampler_ShapeLightTexture1,
        lightUV).r;

    visibility = saturate(mask * _HDREmulationScale);
#endif

    float3 directLight = _TorchColor.rgb * strength * visibility;

    // Terrain retains ambient illumination outside the torch.
    sprite.rgb *= max(_ActorAmbient, 0.0) + directLight;

    // Actors are revealed by torch light, excluding ambient light.
    if (_RevealRange > 0)
    {
        float brightness = dot(
            directLight,
            float3(0.299, 0.587, 0.114));

        sprite.a *= saturate(brightness / _RevealRange);
    }

    return sprite;
}
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NormalsRenderingVertex
            #pragma fragment NormalsRenderingFragment

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4   color           : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START( UnityPerMaterial )
                half4 _Color;
                half _RevealRange;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;

                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
                // Setup instancing for SpriteFlip is used in NormalsRenderingShared
                SetUpSpriteInstanceProperties();

                return CommonNormalsFragment(input, input.color);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue"="Transparent" "RenderType"="Transparent"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
          
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _RevealRange;
            CBUFFER_END

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color *_Color * unity_SpriteColor;
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                return CommonUnlitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
