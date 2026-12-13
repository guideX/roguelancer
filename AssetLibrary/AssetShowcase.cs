using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Roguelancer.AssetLibrary
{
    /// <summary>
    /// Opt-in development showcase for ASSET2 converted assets (<c>--asset-showcase</c>).
    /// Uses the production ship/station BasicEffect configuration so what is seen here is what
    /// gameplay would draw. It does not touch saves, NPC spawning, missions or the phase marker.
    ///
    /// Interactive keys: Left/Right asset, Up/Down category jump, mouse-drag or A/D/W/S orbit,
    /// wheel or +/- zoom, B background, G axis gizmo, Esc quit.
    /// Automated: <c>--asset-showcase-capture=DIR</c> renders every entry from fixed views to PNG,
    /// writes DIR/showcase_results.json and exits. <c>--asset-showcase-filter=TEXT</c> limits entries.
    /// </summary>
    public sealed class AssetShowcase : IDisposable
    {
        private sealed class Loaded
        {
            public AssetLibraryEntry Entry;
            public Model Model;
            public Texture2D Texture;
            public string Error;
            public double LoadMs;
            public int Meshes, Parts, TexturedParts, Triangles, Vertices;
            public BoundingSphere Bounds;
        }

        private readonly GraphicsDevice _gd;
        private readonly ContentManager _gameContent;
        private readonly ContentManager _localContent;
        private readonly SpriteBatch _sprite;
        private readonly SpriteFont _font;
        private readonly Texture2D _pixel;
        private readonly List<AssetLibraryEntry> _entries;
        private readonly List<AssetLibraryEntry> _skyEntries;
        private readonly Dictionary<string, Loaded> _cache = new();
        private readonly SpaceSkybox _skybox;
        private readonly BasicEffect _lineEffect;
        private readonly string _captureDir;
        private readonly List<Dictionary<string, object>> _results = new();
        private readonly string _registryPath;

        private int _index;
        private int _skyIndex = -1;
        private float _yaw = MathHelper.ToRadians(35), _pitch = MathHelper.ToRadians(18), _zoom = 1f;
        private bool _gizmo = true;
        private KeyboardState _prevKeys;
        private MouseState _prevMouse;
        private int _captureCursor;

        public bool Finished { get; private set; }

        private static readonly (string Name, float Yaw, float Pitch)[] CaptureViews =
        {
            ("three_quarter", 35f, 18f), ("front", 0f, 5f), ("side", 90f, 5f), ("rear", 180f, 5f), ("top", 0f, 85f)
        };

        public AssetShowcase(GraphicsDevice gd, IServiceProvider services, ContentManager gameContent, SpriteFont font, string[] args)
        {
            _gd = gd;
            _gameContent = gameContent;
            _font = font;
            _sprite = new SpriteBatch(gd);
            _pixel = new Texture2D(gd, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _lineEffect = new BasicEffect(gd) { VertexColorEnabled = true, LightingEnabled = false };
            _skybox = new SpaceSkybox(gd);

            string baseDir = AppContext.BaseDirectory;
            _registryPath = Arg(args, "--asset-showcase-registry=") ?? Path.Combine(baseDir, "Configuration", "asset_library", "asset_registry.json");
            var registry = File.Exists(_registryPath) ? AssetLibraryRegistry.Load(_registryPath) : new AssetLibraryRegistry();
            string localRoot = Arg(args, "--asset-showcase-root=")
                ?? Environment.GetEnvironmentVariable("ROGUELANCER_ASSET_ROOT")
                ?? registry.LocalContentRoot;
            _localContent = !string.IsNullOrWhiteSpace(localRoot) && Directory.Exists(localRoot)
                ? new AbsoluteRootContentManager(services, localRoot)
                : null;
            Console.WriteLine($"[ASSET SHOWCASE] registry={_registryPath} entries={registry.Assets.Count} skyboxes={registry.Skyboxes.Count} localRoot={(localRoot ?? "<none>")} localAvailable={_localContent != null}");

            string filter = Arg(args, "--asset-showcase-filter=");
            _entries = registry.Assets.Where(e => filter == null || e.Id.Contains(filter, StringComparison.OrdinalIgnoreCase) || e.Category.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
            _skyEntries = registry.Skyboxes.ToList();
            _captureDir = Arg(args, "--asset-showcase-capture=");
            if (_captureDir != null) Directory.CreateDirectory(_captureDir);
        }

        private static string Arg(string[] args, string prefix) =>
            args?.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?.Substring(prefix.Length).Trim('"');

        private ContentManager ContentFor(AssetLibraryEntry e) =>
            string.Equals(e.ContentRoot, "game", StringComparison.OrdinalIgnoreCase) ? _gameContent : _localContent;

        private Loaded Get(AssetLibraryEntry e)
        {
            if (_cache.TryGetValue(e.Id, out var l)) return l;
            l = new Loaded { Entry = e };
            var sw = Stopwatch.StartNew();
            try
            {
                var content = ContentFor(e) ?? throw new ContentLoadException("local content root unavailable (assets pending licence are kept outside the repository)");
                if (e.RenderProfile == "skybox")
                {
                    l.Texture = content.Load<Texture2D>(e.Asset);
                }
                else
                {
                    l.Model = content.Load<Model>(e.Asset);
                    Measure(l);
                }
            }
            catch (Exception ex)
            {
                l.Error = ex.GetType().Name + ": " + ex.Message;
                Console.WriteLine($"[ASSET SHOWCASE] LOAD FAIL {e.Id}: {ex}");
            }
            l.LoadMs = sw.Elapsed.TotalMilliseconds;
            _cache[e.Id] = l;
            return l;
        }

        private Matrix WorldFor(AssetLibraryEntry e)
        {
            Matrix scale = Matrix.CreateScale(e.Scale <= 0 ? 1f : e.Scale);
            return e.RenderProfile switch
            {
                // identical to Ship.Draw at the origin with no tilt
                "ship" => scale * Ship.CreateModelWorldMatrix(Vector3.Zero, Matrix.Identity, Matrix.Identity),
                _ => scale,
            };
        }

        private void Measure(Loaded l)
        {
            var bones = new Matrix[l.Model.Bones.Count];
            l.Model.CopyAbsoluteBoneTransformsTo(bones);
            Matrix world = WorldFor(l.Entry);
            BoundingSphere? total = null;
            foreach (var mesh in l.Model.Meshes)
            {
                l.Meshes++;
                var s = mesh.BoundingSphere.Transform(bones[mesh.ParentBone.Index] * world);
                total = total == null ? s : BoundingSphere.CreateMerged(total.Value, s);
                foreach (var part in mesh.MeshParts)
                {
                    l.Parts++;
                    l.Triangles += part.PrimitiveCount;
                    l.Vertices += part.NumVertices;
                    if (part.Effect is BasicEffect be && be.Texture != null) l.TexturedParts++;
                }
            }
            l.Bounds = total ?? new BoundingSphere(Vector3.Zero, 1f);
        }

        public void Update(GameTime gameTime)
        {
            var k = Keyboard.GetState();
            var m = Mouse.GetState();
            bool Pressed(Keys key) => k.IsKeyDown(key) && !_prevKeys.IsKeyDown(key);
            if (_captureDir == null && _entries.Count > 0)
            {
                if (Pressed(Keys.Right)) _index = (_index + 1) % _entries.Count;
                if (Pressed(Keys.Left)) _index = (_index + _entries.Count - 1) % _entries.Count;
                if (Pressed(Keys.Down) || Pressed(Keys.Up))
                {
                    int dir = Pressed(Keys.Down) ? 1 : -1;
                    string cat = _entries[_index].Category;
                    for (int i = 1; i < _entries.Count; i++)
                    {
                        int j = ((_index + dir * i) % _entries.Count + _entries.Count) % _entries.Count;
                        if (_entries[j].Category != cat) { _index = j; break; }
                    }
                }
                if (Pressed(Keys.B) && _skyEntries.Count > 0) _skyIndex = _skyIndex + 1 >= _skyEntries.Count ? -1 : _skyIndex + 1;
                if (Pressed(Keys.G)) _gizmo = !_gizmo;
                float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
                if (k.IsKeyDown(Keys.A)) _yaw -= dt * 1.5f;
                if (k.IsKeyDown(Keys.D)) _yaw += dt * 1.5f;
                if (k.IsKeyDown(Keys.W)) _pitch += dt;
                if (k.IsKeyDown(Keys.S)) _pitch -= dt;
                if (m.LeftButton == ButtonState.Pressed && _prevMouse.LeftButton == ButtonState.Pressed)
                {
                    _yaw += (m.X - _prevMouse.X) * 0.01f;
                    _pitch += (m.Y - _prevMouse.Y) * 0.01f;
                }
                int wheel = m.ScrollWheelValue - _prevMouse.ScrollWheelValue;
                if (wheel != 0) _zoom *= wheel > 0 ? 0.9f : 1.1f;
                if (k.IsKeyDown(Keys.OemPlus) || k.IsKeyDown(Keys.Add)) _zoom *= 0.98f;
                if (k.IsKeyDown(Keys.OemMinus) || k.IsKeyDown(Keys.Subtract)) _zoom *= 1.02f;
                _pitch = MathHelper.Clamp(_pitch, -1.5f, 1.5f);
                _zoom = MathHelper.Clamp(_zoom, 0.05f, 20f);
                if (Pressed(Keys.Escape)) Finished = true;
            }
            _prevKeys = k;
            _prevMouse = m;
        }

        public void Draw(GameTime gameTime)
        {
            if (_captureDir != null)
            {
                CaptureNext();
                return;
            }
            var vp = _gd.Viewport;
            if (_entries.Count == 0)
            {
                _gd.Clear(Color.Black);
                DrawText(new[] { "ASSET SHOWCASE: registry has no entries", _registryPath });
                return;
            }
            var l = Get(_entries[_index]);
            DrawScene(l, _yaw, _pitch, _zoom, vp.AspectRatio, _skyIndex >= 0 ? Get(_skyEntries[_skyIndex]).Texture : null);
            DrawText(Describe(l, _skyIndex >= 0 ? _skyEntries[_skyIndex].Id : "starless"));
        }

        private void DrawScene(Loaded l, float yaw, float pitch, float zoom, float aspect, Texture2D sky)
        {
            _gd.Clear(new Color(18, 20, 26));
            var b = l.Bounds.Radius > 0 ? l.Bounds : new BoundingSphere(Vector3.Zero, 1f);
            float dist = b.Radius * 2.6f * zoom;
            // yaw 0 = camera in front of the ship, i.e. on the game's forward axis (-Z) looking back at the nose
            var dir = new Vector3((float)(Math.Sin(yaw) * Math.Cos(pitch)), (float)Math.Sin(pitch), (float)(-Math.Cos(yaw) * Math.Cos(pitch)));
            var eye = b.Center + dir * dist;
            var view = Matrix.CreateLookAt(eye, b.Center, Math.Abs(pitch) > 1.4f ? Vector3.Forward : Vector3.Up);
            var proj = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, aspect, Math.Max(dist * 0.001f, 0.01f), dist * 20f + b.Radius * 4f);
            if (sky != null)
            {
                _skybox.Texture = sky;
                var skyProj = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, aspect, 0.1f, 100f);
                _skybox.Draw(view, skyProj);
            }
            else if (l.Texture != null)
            {
                _skybox.Texture = l.Texture;
                var skyProj = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, aspect, 0.1f, 100f);
                _skybox.Draw(Matrix.CreateLookAt(Vector3.Zero, -dir, Math.Abs(pitch) > 1.4f ? Vector3.Forward : Vector3.Up), skyProj);
            }

            _gd.DepthStencilState = DepthStencilState.Default;
            _gd.BlendState = BlendState.Opaque;
            _gd.RasterizerState = RasterizerState.CullCounterClockwise;
            _gd.SamplerStates[0] = l.Entry.Sampler == "point" ? SamplerState.PointWrap : SamplerState.LinearWrap;
            if (l.Model != null) DrawModel(l, view, proj);
            if (_gizmo && l.Model != null) DrawGizmo(b, view, proj);
        }

        private void DrawModel(Loaded l, Matrix view, Matrix proj)
        {
            var bones = new Matrix[l.Model.Bones.Count];
            l.Model.CopyAbsoluteBoneTransformsTo(bones);
            Matrix world = WorldFor(l.Entry);
            // the same sun direction the space scene uses for lit hulls
            var light = Vector3.Normalize(new Vector3(-0.5f, -0.6f, -0.4f));
            foreach (var mesh in l.Model.Meshes)
            {
                foreach (var effect in mesh.Effects)
                {
                    if (effect is not BasicEffect be) continue;
                    Matrix w = bones[mesh.ParentBone.Index] * world;
                    if (l.Entry.RenderProfile == "ship")
                    {
                        Ship.ConfigureModelEffect(be, w, view, proj, light, new Vector3(0.9f, 0.9f, 1.0f), new Vector3(0.5f, 0.5f, 0.6f), new Vector3(0.2f, 0.2f, 0.25f));
                    }
                    else
                    {
                        Station.ConfigureStationEffect(be, w, view, proj, light, Station.StationDiffuseLight, Station.StationSpecularLight, Station.StationAmbientLight);
                        if (l.Entry.RenderProfile == "interior")
                        {
                            // interiors are lit by fixtures, not a sun: brighter ambient so nothing reads as a void
                            be.AmbientLightColor = new Vector3(0.38f, 0.38f, 0.42f);
                            be.DirectionalLight1.Enabled = true;
                            be.DirectionalLight1.Direction = Vector3.Normalize(new Vector3(0.6f, -0.3f, 0.7f));
                            be.DirectionalLight1.DiffuseColor = new Vector3(0.35f, 0.37f, 0.42f);
                        }
                    }
                    be.TextureEnabled = be.Texture != null;
                }
                mesh.Draw();
            }
        }

        private void DrawGizmo(BoundingSphere b, Matrix view, Matrix proj)
        {
            float s = b.Radius * 1.2f;
            var c = b.Center;
            var v = new[]
            {
                new VertexPositionColor(c, Color.Red), new VertexPositionColor(c + Vector3.Right * s, Color.Red),
                new VertexPositionColor(c, Color.Lime), new VertexPositionColor(c + Vector3.Up * s, Color.Lime),
                new VertexPositionColor(c, Color.DeepSkyBlue), new VertexPositionColor(c + Vector3.Forward * s, Color.DeepSkyBlue),
            };
            _lineEffect.World = Matrix.Identity;
            _lineEffect.View = view;
            _lineEffect.Projection = proj;
            _gd.DepthStencilState = DepthStencilState.None;
            foreach (var p in _lineEffect.CurrentTechnique.Passes)
            {
                p.Apply();
                _gd.DrawUserPrimitives(PrimitiveType.LineList, v, 0, 3);
            }
            _gd.DepthStencilState = DepthStencilState.Default;
        }

        private string[] Describe(Loaded l, string sky)
        {
            var e = l.Entry;
            return new[]
            {
                $"[{_index + 1}/{_entries.Count}] {e.DisplayName}  ({e.Id})",
                $"{e.Category}  profile={e.RenderProfile}  content={e.ContentRoot}  licence={e.LicenseStatus}",
                l.Error != null ? "LOAD ERROR: " + l.Error :
                    $"meshes={l.Meshes} parts={l.Parts} textured={l.TexturedParts} tris={l.Triangles} verts={l.Vertices} radius={l.Bounds.Radius:0.##} load={l.LoadMs:0}ms",
                $"background={sky}   gizmo: red +X, green +Y up, blue -Z game forward",
                "Left/Right asset  Up/Down category  drag/WASD orbit  wheel zoom  B background  G gizmo  Esc quit",
            };
        }

        private void DrawText(string[] lines)
        {
            if (_font == null) return;
            _sprite.Begin();
            float y = 12;
            foreach (var line in lines)
            {
                var size = _font.MeasureString(line);
                _sprite.Draw(_pixel, new Rectangle(8, (int)y - 2, (int)size.X + 8, (int)size.Y + 2), new Color(0, 0, 0, 170));
                _sprite.DrawString(_font, line, new Vector2(12, y), Color.White);
                y += size.Y + 4;
            }
            _sprite.End();
        }

        /// <summary>Renders one entry per frame from every capture view, then writes results and finishes.</summary>
        private void CaptureNext()
        {
            int total = _entries.Count + _skyEntries.Count;
            if (_captureCursor >= total)
            {
                File.WriteAllText(Path.Combine(_captureDir, "showcase_results.json"),
                    JsonSerializer.Serialize(_results, new JsonSerializerOptions { WriteIndented = true }));
                Console.WriteLine($"[ASSET SHOWCASE] capture complete: {_results.Count} entries -> {_captureDir}");
                Finished = true;
                _gd.Clear(Color.Black);
                return;
            }
            bool isSky = _captureCursor >= _entries.Count;
            var entry = isSky ? _skyEntries[_captureCursor - _entries.Count] : _entries[_captureCursor];
            _captureCursor++;
            var l = Get(entry);
            var files = new List<string>();
            string error = l.Error;
            if (error == null)
            {
                const int w = 1280, h = 720;
                using var rt = new RenderTarget2D(_gd, w, h, false, SurfaceFormat.Color, DepthFormat.Depth24);
                var views = isSky
                    ? new[] { ("seam_minus_z", 0f, 0f), ("plus_x", 90f, 0f), ("plus_z", 180f, 0f), ("up", 0f, 80f) }
                    : CaptureViews;
                try
                {
                    foreach (var (name, yaw, pitch) in views)
                    {
                        _gd.SetRenderTarget(rt);
                        DrawScene(l, MathHelper.ToRadians(yaw), MathHelper.ToRadians(pitch), 1f, w / (float)h, null);
                        _index = _entries.IndexOf(entry);
                        DrawText(new[] { $"{entry.DisplayName} [{entry.Id}] view={name}", $"tris={l.Triangles} parts={l.Parts} textured={l.TexturedParts} radius={l.Bounds.Radius:0.##} licence={entry.LicenseStatus}" });
                        _gd.SetRenderTarget(null);
                        string file = $"{entry.Id}_{name}.png";
                        using (var fs = File.Create(Path.Combine(_captureDir, file))) rt.SaveAsPng(fs, w, h);
                        files.Add(file);
                    }
                }
                catch (Exception ex)
                {
                    _gd.SetRenderTarget(null);
                    error = "render: " + ex.GetType().Name + ": " + ex.Message;
                }
            }
            _results.Add(new Dictionary<string, object>
            {
                ["id"] = entry.Id, ["profile"] = entry.RenderProfile, ["content_root"] = entry.ContentRoot, ["asset"] = entry.Asset,
                ["loaded"] = error == null, ["error"] = error, ["load_ms"] = Math.Round(l.LoadMs, 1),
                ["meshes"] = l.Meshes, ["parts"] = l.Parts, ["textured_parts"] = l.TexturedParts, ["triangles"] = l.Triangles,
                ["vertices"] = l.Vertices, ["bounds_radius"] = l.Bounds.Radius, ["bounds_center"] = new[] { l.Bounds.Center.X, l.Bounds.Center.Y, l.Bounds.Center.Z },
                ["texture"] = l.Texture == null ? null : $"{l.Texture.Width}x{l.Texture.Height} mips={l.Texture.LevelCount}",
                ["captures"] = files,
            });
            Console.WriteLine($"[ASSET SHOWCASE] {entry.Id}: {(error == null ? "ok" : error)} tris={l.Triangles} radius={l.Bounds.Radius:0.##}");
            _gd.Clear(Color.Black);
        }

        public void Dispose()
        {
            _skybox.Dispose();
            _lineEffect.Dispose();
            _sprite.Dispose();
            _pixel.Dispose();
            _localContent?.Unload();
            _localContent?.Dispose();
        }
    }
}
