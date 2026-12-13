using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Roguelancer.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roguelancer
{
    /// <summary>
    /// Represents a station space object.
    /// </summary>
    public class Station : SpaceObject
    {
        /// <summary>
        /// Model
        /// </summary>
        public Model Model { get; }

        /// <summary>
        /// Station Configuration
        /// </summary>
        public StationConfig Config { get; }

        /// <summary>
        /// Faction ownership for docking and reputation checks.
        /// </summary>
        public string FactionId { get; }

        /// <summary>
        /// Docking range - distance at which a ship can dock
        /// </summary>
        public float DockingRange { get; set; }

        /// <summary>
        /// Current rotation angle for animated rotation
        /// </summary>
        private float _currentRotationY = 0f;

        private bool _hasLoggedDrawAttempt = false;

        // Station albedos are authored as already-readable industrial surfaces.
        // Keep the spaceflight ship profile unchanged, but use a restrained
        // single-light profile here so bright gray albedo texels do not wash out
        // the panel detail. EnableDefaultLighting turns on three lights, so the
        // unused two are explicitly disabled below.
        internal static readonly Vector3 StationDiffuseLight = new(0.58f, 0.60f, 0.66f);
        internal static readonly Vector3 StationSpecularLight = new(0.10f, 0.11f, 0.13f);
        internal static readonly Vector3 StationAmbientLight = new(0.09f, 0.10f, 0.12f);

        /// <summary>
        /// Station
        /// </summary>
        /// <param name="config"></param>
        /// <param name="model"></param>
        public Station(StationConfig config, Model model)
            : base(config.Description, config.StartupPosition, config.Radius)
        {
            Config = config;
            Model = model;
            FactionId = FactionManager.NormalizeFactionId(config.FactionId);
            DockingRange = config.DockingRange;
            LogMaterialDiagnostics();
        }

        /// <summary>
        /// Get the world-space docking point for this station
        /// </summary>
        public Vector3 GetDockingPoint()
        {
            // Transform the relative docking point by the station's rotation and position
            Matrix rotation = Matrix.CreateRotationX(Config.StartupModelRotationX) *
                            Matrix.CreateRotationY(_currentRotationY) *
                            Matrix.CreateRotationZ(Config.StartupModelRotationZ);
            
            Vector3 scaledDockingPoint = Config.DockingPoint * Config.Scale;
            Vector3 rotatedPoint = Vector3.Transform(scaledDockingPoint, rotation);
            return Position + rotatedPoint;
        }

        /// <summary>
        /// Get the approach point (distance from docking point)
        /// </summary>
        public Vector3 GetApproachPoint()
        {
            Vector3 dockingPoint = GetDockingPoint();
            Vector3 directionToStation = Vector3.Normalize(Position - dockingPoint);
            return dockingPoint + directionToStation * Config.DockingApproachDistance;
        }

        /// <summary>
        /// Update station (handle rotation animation)
        /// </summary>
        public void Update(GameTime gameTime)
        {
            if (Config.RotationSpeed > 0)
            {
                float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
                _currentRotationY += Config.RotationSpeed * deltaTime;
                
                // Wrap around at 2?
                if (_currentRotationY > MathHelper.TwoPi)
                {
                    _currentRotationY -= MathHelper.TwoPi;
                }
            }
        }

        /// <summary>
        /// Draw
        /// </summary>
        /// <param name="view"></param>
        /// <param name="projection"></param>
        /// <param name="lightDirection"></param>
        public void Draw(Matrix view, Matrix projection, Vector3 lightDirection)
        {
            if (Model == null)
            {
                if (!_hasLoggedDrawAttempt)
                {
                    Console.WriteLine($"[STATION DRAW] {Name} has no model!");
                    _hasLoggedDrawAttempt = true;
                }
                return;
            }

            if (!_hasLoggedDrawAttempt)
            {
                Console.WriteLine($"[STATION DRAW] Drawing {Name} at {Position}");
                Console.WriteLine($"[STATION DRAW] Model has {Model.Meshes.Count} meshes");
                Console.WriteLine($"[STATION DRAW] Radius: {Radius}");
                _hasLoggedDrawAttempt = true;
            }

            // Use configured scale for the station - stations should be HUGE!
            float stationScale = Config.Scale; // Use scale from config (default 10x)
            
            // Apply animated rotation if rotation speed is set
            float rotationY = Config.RotationSpeed > 0 ? _currentRotationY : Config.StartupModelRotationY;
            
            var world = Matrix.CreateScale(stationScale) *
                        Matrix.CreateRotationX(Config.StartupModelRotationX) *
                        Matrix.CreateRotationY(rotationY) *
                        Matrix.CreateRotationZ(Config.StartupModelRotationZ) *
                        Matrix.CreateTranslation(Position);

            foreach (var mesh in Model.Meshes)
            {
                // Check if the mesh has texture coordinates
                bool hasTextureCoordinates = mesh.MeshParts.Any(part =>
                    part.VertexBuffer.VertexDeclaration.GetVertexElements().Any(element =>
                        element.VertexElementUsage == VertexElementUsage.TextureCoordinate && element.UsageIndex == 0
                    )
                );

                foreach (BasicEffect effect in mesh.Effects)
                {
                    ConfigureStationEffect(
                        effect,
                        world,
                        view,
                        projection,
                        lightDirection,
                        StationDiffuseLight,
                        StationSpecularLight,
                        StationAmbientLight);
                    effect.TextureEnabled = hasTextureCoordinates && effect.Texture != null;
                    if (!effect.TextureEnabled && effect.DiffuseColor == Vector3.One)
                        effect.DiffuseColor = new Vector3(0.45f, 0.48f, 0.52f);
                }
                mesh.Draw();
            }
        }

        internal static void ConfigureStationEffect(
            BasicEffect effect,
            Matrix world,
            Matrix view,
            Matrix projection,
            Vector3 lightDirection,
            Vector3 diffuseColor,
            Vector3 specularColor,
            Vector3 ambientLightColor)
        {
            Ship.ConfigureModelEffect(
                effect,
                world,
                view,
                projection,
                lightDirection,
                diffuseColor,
                specularColor,
                ambientLightColor);

            // BasicEffect.EnableDefaultLighting() enables all three directional
            // lights. A station only needs the system sun plus a small ambient
            // term; leaving the two defaults active is what made the bright
            // station albedo read as a featureless white silhouette.
            effect.DirectionalLight0.Enabled = true;
            effect.DirectionalLight0.Direction = lightDirection;
            effect.DirectionalLight1.Enabled = false;
            effect.DirectionalLight2.Enabled = false;
            effect.SpecularColor = new Vector3(0.12f, 0.13f, 0.15f);
            effect.SpecularPower = 8.0f;
        }

        private void LogMaterialDiagnostics()
        {
            if (Model == null)
            {
                string modelPath = Config.ModelPath ?? "<none>";
                Console.WriteLine(
                    $"[STATION MATERIAL] name={Name}, model={modelPath}, no model loaded");
                return;
            }

            int effectCount = 0;
            int texturedEffects = 0;
            int missingTextureEffects = 0;
            int meshesWithTextureCoordinates = 0;
            HashSet<string> textureNames = new(StringComparer.OrdinalIgnoreCase);
            HashSet<string> diffuseColors = new(StringComparer.Ordinal);

            foreach (ModelMesh mesh in Model.Meshes)
            {
                bool hasTextureCoordinates = mesh.MeshParts.Any(part =>
                    part.VertexBuffer.VertexDeclaration.GetVertexElements().Any(element =>
                        element.VertexElementUsage == VertexElementUsage.TextureCoordinate && element.UsageIndex == 0));
                if (hasTextureCoordinates) meshesWithTextureCoordinates++;

                foreach (BasicEffect effect in mesh.Effects)
                {
                    effectCount++;
                    if (effect.Texture is not null)
                    {
                        texturedEffects++;
                        if (!string.IsNullOrWhiteSpace(effect.Texture.Name)) textureNames.Add(effect.Texture.Name);
                    }
                    else if (hasTextureCoordinates)
                    {
                        missingTextureEffects++;
                    }

                    diffuseColors.Add($"({effect.DiffuseColor.X:0.###},{effect.DiffuseColor.Y:0.###},{effect.DiffuseColor.Z:0.###})");
                }
            }

            string textures = textureNames.Count == 0 ? "<none>" : string.Join(", ", textureNames);
            string colors = diffuseColors.Count == 0 ? "<none>" : string.Join(", ", diffuseColors);
            Console.WriteLine(
                $"[STATION MATERIAL] name={Name}, model={Config.ModelPath}, meshes={Model.Meshes.Count}, " +
                $"meshesWithUv={meshesWithTextureCoordinates}, effects={effectCount}, texturedEffects={texturedEffects}, " +
                $"missingTextureEffects={missingTextureEffects}, textureNames={textures}, diffuseColors={colors}");
        }
    }
}
