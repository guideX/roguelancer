using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Roguelancer
{
    /// <summary>
    /// Reusable equirectangular (2:1 panorama) space background.
    /// The sphere is always centred on the camera and drawn first with depth
    /// writes off, so it never parallaxes or clips against scene geometry.
    /// Seam: the sphere duplicates the u=0/u=1 column so the panorama wraps
    /// without a stretched strip; the texture should be built with mipmaps.
    /// </summary>
    public sealed class SpaceSkybox : IDisposable
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly BasicEffect _effect;
        private readonly VertexBuffer _vertices;
        private readonly IndexBuffer _indices;
        private readonly int _primitiveCount;

        public Texture2D Texture { get; set; }

        /// <summary>Extra yaw (radians) so a panorama's bright band can be oriented per system.</summary>
        public float Yaw { get; set; }

        /// <summary>Multiplier applied to the panorama so it stays a background, not a light source.</summary>
        public float Brightness { get; set; } = 1.0f;

        public SpaceSkybox(GraphicsDevice graphicsDevice, int longitudeSegments = 64, int latitudeSegments = 32)
        {
            _graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));
            var verts = new VertexPositionTexture[(longitudeSegments + 1) * (latitudeSegments + 1)];
            int v = 0;
            for (int lat = 0; lat <= latitudeSegments; lat++)
            {
                float vCoord = lat / (float)latitudeSegments;
                float theta = vCoord * MathHelper.Pi;              // 0 at +Y (north pole)
                for (int lon = 0; lon <= longitudeSegments; lon++)
                {
                    float uCoord = lon / (float)longitudeSegments;
                    float phi = uCoord * MathHelper.TwoPi;
                    var p = new Vector3(
                        (float)(Math.Sin(theta) * Math.Sin(phi)),
                        (float)Math.Cos(theta),
                        (float)(-Math.Sin(theta) * Math.Cos(phi)));
                    verts[v++] = new VertexPositionTexture(p, new Vector2(uCoord, vCoord));
                }
            }

            var idx = new short[longitudeSegments * latitudeSegments * 6];
            int i = 0;
            int stride = longitudeSegments + 1;
            for (int lat = 0; lat < latitudeSegments; lat++)
            {
                for (int lon = 0; lon < longitudeSegments; lon++)
                {
                    short a = (short)(lat * stride + lon);
                    short b = (short)(a + stride);
                    // wound for viewing from inside the sphere
                    idx[i++] = a; idx[i++] = (short)(a + 1); idx[i++] = b;
                    idx[i++] = b; idx[i++] = (short)(a + 1); idx[i++] = (short)(b + 1);
                }
            }

            _vertices = new VertexBuffer(graphicsDevice, typeof(VertexPositionTexture), verts.Length, BufferUsage.WriteOnly);
            _vertices.SetData(verts);
            _indices = new IndexBuffer(graphicsDevice, IndexElementSize.SixteenBits, idx.Length, BufferUsage.WriteOnly);
            _indices.SetData(idx);
            _primitiveCount = idx.Length / 3;
            _effect = new BasicEffect(graphicsDevice) { TextureEnabled = true, LightingEnabled = false, VertexColorEnabled = false };
        }

        /// <summary>Draws the panorama around the camera. Call before any scene geometry.</summary>
        public void Draw(Matrix view, Matrix projection)
        {
            if (Texture == null) return;

            var oldDepth = _graphicsDevice.DepthStencilState;
            var oldRaster = _graphicsDevice.RasterizerState;
            var oldBlend = _graphicsDevice.BlendState;
            var oldSampler = _graphicsDevice.SamplerStates[0];

            // Remove the camera translation: the sky is infinitely far away.
            Matrix rotationOnly = view;
            rotationOnly.Translation = Vector3.Zero;

            _graphicsDevice.DepthStencilState = DepthStencilState.None;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.SamplerStates[0] = SamplerState.LinearWrap;

            _effect.Texture = Texture;
            _effect.DiffuseColor = new Vector3(Brightness);
            _effect.World = Matrix.CreateRotationY(Yaw) * Matrix.CreateScale(10f);
            _effect.View = rotationOnly;
            _effect.Projection = projection;
            _graphicsDevice.SetVertexBuffer(_vertices);
            _graphicsDevice.Indices = _indices;
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _primitiveCount);
            }

            _graphicsDevice.DepthStencilState = oldDepth;
            _graphicsDevice.RasterizerState = oldRaster;
            _graphicsDevice.BlendState = oldBlend;
            _graphicsDevice.SamplerStates[0] = oldSampler;
        }

        public void Dispose()
        {
            _effect.Dispose();
            _vertices.Dispose();
            _indices.Dispose();
        }
    }
}
