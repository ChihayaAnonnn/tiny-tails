// The left half holds the loose thread and shadow. Rotate only the right half.
Texture2D<float4> atlas : register(t0);
SamplerState linearClamp : register(s0);
cbuffer Rotation : register(b0) { float2 turn; float inverseSize; float unused; };

float4 fs(float4 pos : SV_Position) : SV_Target {
    float2 p = pos.xy * inverseSize - .5;
    float4 base = atlas.Load(int3(pos.xy, 0));
    if (dot(p,p) > .10) return base;
    float2 q = float2(turn.x*p.x - turn.y*p.y, turn.y*p.x + turn.x*p.y);
    float4 ball = atlas.SampleLevel(linearClamp, float2(.75 + q.x*.5, .5 + q.y), 0);
    return ball + base * (1 - ball.a);
}
