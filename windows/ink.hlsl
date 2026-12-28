// GDI+ draws speech, toys and stickers in premultiplied BGRA at the exact target size.
Texture2D<float4> ink : register(t0);
float4 fs(float4 pos : SV_Position) : SV_Target {
    return ink.Load(int3(pos.xy, 0));
}
