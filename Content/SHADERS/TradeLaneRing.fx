// RogueLancer trade-lane ring shading.
//   Hull     - panel texture x material colour x baked AO (vertex colour), wrapped
//              Blinn-Phong key light, cool rim, and a soft cyan bounce on surfaces
//              that face the lane axis (light from the ring's own emitters).
//   Emissive - energy strips. UV.x of the chase mesh is angle/360, so a light
//              runs around the ring; the lane-wide sequence and pass-through
//              pulse arrive through EnergyLevel.
// Model space: the lane axis is +Z, ring plane is XY.

float4x4 World;
float4x4 ViewProjection;
float3 CameraPosition;
float3 LightDirection;      // direction the light travels
float3 LightColor;
float3 AmbientColor;
float3 BaseColor;
float3 EnergyColor;
float EnergyLevel;          // emissive multiplier (sequence + pulse + disruption)
float BounceLevel;          // cyan bounce on inward-facing hull
float ChaseAmount;          // 0 = steady strip, 1 = full chase modulation
float ChasePosition;        // 0..1 head position of the chase light around the ring

texture PanelTexture;
sampler PanelSampler = sampler_state
{
    Texture = <PanelTexture>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = Linear;
    AddressU = Wrap;
    AddressV = Wrap;
};

struct HullIn
{
    float4 Position : POSITION0;
    float3 Normal   : NORMAL0;
    float2 UV       : TEXCOORD0;
    float4 Color    : COLOR0;
};

struct HullOut
{
    float4 Position : POSITION0;
    float2 UV       : TEXCOORD0;
    float3 Normal   : TEXCOORD1;
    float3 ToEye    : TEXCOORD2;
    float2 AoBounce : TEXCOORD3;
};

HullOut HullVS(HullIn input)
{
    HullOut o;
    float4 wp = mul(input.Position, World);
    o.Position = mul(wp, ViewProjection);
    o.UV = input.UV;
    o.Normal = mul(input.Normal, (float3x3)World);
    o.ToEye = CameraPosition - wp.xyz;
    float2 radial = normalize(input.Position.xy + float2(0.0001, 0.0001));
    float facing = saturate(-dot(input.Normal.xy, radial));
    o.AoBounce = float2(input.Color.r, facing * facing * BounceLevel);
    return o;
}

float4 HullPS(HullOut input) : COLOR0
{
    float4 tex = tex2D(PanelSampler, input.UV);
    float3 n = normalize(input.Normal);
    float3 v = normalize(input.ToEye);
    float3 l = -LightDirection;
    float ndl = dot(n, l);
    float diffuse = saturate(ndl * 0.8 + 0.2);
    float3 h = normalize(l + v);
    float spec = pow(saturate(dot(n, h)), 28.0) * (0.15 + tex.a * 0.7) * saturate(ndl * 4.0);
    float rim = pow(1.0 - saturate(dot(n, v)), 3.0) * 0.22;
    float ao = input.AoBounce.x;
    float3 albedo = tex.rgb * BaseColor * 1.7;
    float3 color = albedo * (AmbientColor + LightColor * diffuse) * ao;
    color += LightColor * spec * 0.55 * ao;
    color += float3(0.30, 0.42, 0.55) * rim * ao;
    color += EnergyColor * albedo * input.AoBounce.y;
    return float4(color, 1.0);
}

struct EmitIn
{
    float4 Position : POSITION0;
    float2 UV       : TEXCOORD0;
};

struct EmitOut
{
    float4 Position : POSITION0;
    float2 UV       : TEXCOORD0;
};

EmitOut EmitVS(EmitIn input)
{
    EmitOut o;
    o.Position = mul(mul(input.Position, World), ViewProjection);
    o.UV = input.UV;
    return o;
}

float4 EmitPS(EmitOut input) : COLOR0
{
    // distance behind the chase head, wrapped around the ring
    float behind = frac(ChasePosition - input.UV.x);
    float tail = pow(1.0 - behind, 10.0);
    float chase = 0.62 + tail * 1.1;
    float level = EnergyLevel * lerp(1.0, chase, ChaseAmount);
    float3 c = EnergyColor * level;
    // hot cores desaturate toward white instead of saturating to neon
    c += saturate(level - 1.0) * 0.35;
    return float4(c, 1.0);
}

technique Hull
{
    pass P0
    {
        VertexShader = compile vs_4_0_level_9_1 HullVS();
        PixelShader = compile ps_4_0_level_9_1 HullPS();
    }
}

technique Emissive
{
    pass P0
    {
        VertexShader = compile vs_4_0_level_9_1 EmitVS();
        PixelShader = compile ps_4_0_level_9_1 EmitPS();
    }
}
