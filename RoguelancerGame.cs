using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Roguelancer.Configuration;
namespace Roguelancer {
    /// <summary>
    /// Roguelancer Game Class
    /// </summary>
    public class RoguelancerGame : Game {
        public const int StartingPlayerCredits = 3000;

        /// <summary>
        /// Graphics
        /// </summary>
        private GraphicsDeviceManager _graphics;
        /// <summary>
        /// Sprite Batch
        /// </summary>
        private SpriteBatch _spriteBatch;
        /// <summary>
        /// Player Ship
        /// </summary>
        private Ship _playerShip;
        /// <summary>
        /// Camera
        /// </summary>
        private Camera _camera;

        // Generic station interior runtime. The explicit session distinguishes
        // a real completed dock from the developer shortcut while keeping the
        // Phase 2 scene/controller implementation isolated from flight update.
        private StationTestScene _stationTestScene;
        private CharacterCamera _stationCharacterCamera;
        private PlayerCharacter _stationPlayerCharacter;
        private readonly List<StationNpc> _stationNpcs = new();
        private readonly CharacterAssetCache _stationCharacterAssets = new();
        private BasicEffect _stationCharacterEffect;
        private Effect? _stationCharacterSkinningEffect;
        private bool _stationTestMode;
        private StationSession _stationSession;
        private readonly List<StationInteraction> _stationInteractions = new();
        private StationShipDealerUI _stationShipDealerUI;
        private StationEquipmentDealerUI _stationEquipmentDealerUI;
        private StationCommodityTraderUI _stationCommodityTraderUI;
        private StationMissionBoardUI _stationMissionBoardUI;
        private FactionBribeOffer _stationBribeOffer;
        private StationNpc _stationBribeNpc;
        private string _stationDialogueText = string.Empty;
        private float _stationDialogueRemaining;
        private bool _stationInteractionKeyHeld;
        private bool _stationTransitioning;
        private bool _stationCharacterLoadAttempted;
        private bool _stationEntryKeyHeld;
        private bool _stationEscapeKeyHeld;
        /// <summary>
        /// Starfield
        /// </summary>
        private Starfield _starfield;
        /// <summary>
        /// Engine Glow
        /// </summary>
        private EngineGlow _engineGlow;
        /// <summary>
        /// Engine Trail
        /// </summary>
        private EngineTrail _engineTrail;
        /// <summary>
        /// Cruise Sparks
        /// </summary>
        private CruiseSparks _cruiseSparks;
        /// <summary>
        /// Charge Particles
        /// </summary>
        private ChargeParticles _chargeParticles;
        /// <summary>
        /// Explosion Particles
        /// </summary>
        private ExplosionParticles _explosionParticles;
        /// <summary>
        /// Hit Impact Particles
        /// </summary>
        private HitImpactParticles _hitImpactParticles;
        /// <summary>
        /// Damage Smoke Particles
        /// </summary>
        private DamageSmokeParticles _damageSmokeParticles;
        /// <summary>
        /// Weapon System
        /// </summary>
        private WeaponSystem _weaponSystem;
        /// <summary>
        /// Missile System
        /// </summary>
        private MissileSystem _missileSystem;
        /// <summary>
        /// Countermeasure System
        /// </summary>
        private CountermeasureSystem _countermeasureSystem;
        /// <summary>
        /// Mine System
        /// </summary>
        private MineSystem _mineSystem;
        private PoliceScanSystem _policeScanSystem;
        private PlayerTargetScanService _playerTargetScan;
        private string _lastPlayerTargetScanFeedback = string.Empty;
        /// <summary>
        /// Sun
        /// </summary>
        private Sun _sun;
        /// <summary>
        /// Font
        /// </summary>
        private SpriteFont _font;
        /// <summary>
        /// Notification Manager
        /// </summary>
        private NotificationManager _notificationManager; // NEW: On-screen messages
        /// <summary>
        /// Configuration Manager
        /// </summary>
        private ConfigurationManager _config;
        private FactionManager _factionManager;
        private ReputationManager _reputationManager;
        private FactionCombatConsequenceService _factionCombatConsequences;
        private FactionBountyRewardService _factionBountyRewards;
        private PoliceFugitiveManager _policeFugitiveManager;
        private PoliceContrabandStopCoordinator _policeContrabandStopCoordinator;
        private PoliceAttentionTransitionNotifier _policeAttentionTransitionNotifier;
        /// <summary>
        /// Lighting Direction
        /// </summary>
        private Vector3 _lightDirection = Vector3.Normalize(new Vector3(1, -1, 1));
        /// <summary>
        /// Space Objects
        /// </summary>
        private List<SpaceObject> _spaceObjects = new();
        /// <summary>
        /// Selected Space Object Index
        /// </summary>
        private int _selectedSpaceObjectIndex = -1;
        private object _selectedNavTarget;
        private string _selectedNavTargetContextLabel = string.Empty;
        private SpaceObject _tradePlanNavigationTarget;
        private bool _tradePlanNavigationRetryQueued;
        private int _tradePlanNavigationRetryAttempts;
        /// <summary>
        /// Npc Ships
        /// </summary>
        private List<NpcShip> _npcShips = new();
        /// <summary>
        /// Wrecks
        /// </summary>
        private List<Wreck> _wrecks = new();
        /// <summary>
        /// Wreck Model
        /// </summary>
        private Model _wreckModel;
        /// <summary>
        /// Markers
        /// </summary>
        private List<Marker3D> _markers = new();
        /// <summary>
        /// Motion Trail
        /// </summary>
        private MotionTrail _motionTrail;
        /// <summary>
        /// Pixel
        /// </summary>
        private Texture2D _pixel;
        /// <summary>
        /// Is Window Focused
        /// </summary>
        private bool _isWindowFocused = true;
        private float _inputCooldown = 0f; // Cooldown timer for input processing
        private const float InputCooldownTime = 0.1f; // 100ms cooldown
        private PlanetManager _planetManager;
        private StationManager _stationManager;

        // Network Manager for multiplayer
        private NetworkManager? _networkManager;
        private GameSettings _gameSettings;
        private float _networkUpdateTimer = 0f;
        private Dictionary<string, RemotePlayer> _remotePlayers = new();

        // Docking system
        private StationDockUI _stationDockUI;
        private PlayerCredits _playerCredits;
        private ShipDealer _shipDealer;
        private CommodityDealer _commodityDealer;
        private MarketIntelligence _marketIntelligence;
        private TradePlanManager _tradePlanManager;
        private EquipmentDealer _equipmentDealer;

        // Mission system
        private MissionManager _missionManager;

        // NPC weapon system (NPC-to-player damage)
        private NpcWeaponSystem _npcWeaponSystem;

        // Mission waypoint/marker/guidance systems
        private MissionWaypointSystem _missionWaypointSystem;
        private MissionMarkerRenderer _missionMarkerRenderer;
        private MissionGuidanceHUD _missionGuidanceHUD;
        private MissionWorldManager _missionWorldManager;

        // Jump hole system
        private JumpHoleManager _jumpHoleManager;
        private int _currentSystemIndex = 1;

        // Tradelane system
        private TradelaneManager _tradelaneManager;

        // Ambient traffic system
        private TrafficManager _trafficManager;
        private EconomicShipmentManager _economicShipments;
        private RogueSmugglingManager _rogueSmuggling;
        private TradeRouteRiskManager _tradeRouteRisk;

        // Cargo pod loot system
        private LootManager _lootManager;
        private PirateCargoDemandService _piracyDemand;
        private NpcPirateCargoDemandService _npcPirateCargoDemand;
        private PirateDemandHailPresentation _pirateDemandHail;

        // Phase 87: discoverable derelict wreck salvage (curated world
        // objects + one-time recovery; loot itself stays in LootManager).
        private readonly DerelictRecoveryService _derelictRecovery = new();
        private readonly List<DerelictWreckObject> _derelictWrecks = new();
        private readonly Dictionary<string, DerelictPresentation> _derelictLastPresentation = new(StringComparer.OrdinalIgnoreCase);

        // Full-route GOTO autopilot
        private GotoAutopilot _gotoAutopilot;

        // System map overlay
        private SystemMap _systemMap;

        // Input state tracking
        private KeyboardState _prevKeys;
        private MouseState _prevMouseState;

        // Debug tracking
        private float _debugTimer = 0f;
        private double _simulationTimestampSeconds;
        private Vector3 _lastPlayerPosition;
        private bool _firstFrame = true;
        private readonly bool _runMarketSmoke;
        private readonly bool _runCommodityMarketSmoke;
        private readonly bool _runMissileSmoke;
        private readonly bool _runCountermeasureSmoke;
        private readonly bool _runMineSmoke;
        private readonly bool _runSaveSmoke;
        private readonly bool _runReputationSmoke;
        private readonly bool _runFactionBribeSmoke;
        private readonly bool _runFactionAccessSmoke;
        private readonly bool _runFactionDockingSmoke;
        private readonly bool _runFactionConsequencesSmoke;
        private readonly bool _runFactionCombatConsequencesSmoke;
        private readonly bool _runFactionReputationRippleSmoke;
        private readonly bool _runFactionDispositionSmoke;
        private readonly bool _runNpcFactionCombatSmoke;
        private readonly bool _runNpcLoadoutSmoke;
        private readonly bool _runWeaponProgressionSmoke;
        private readonly bool _runShieldEquipmentSmoke;
        private readonly bool _runCombatConsumableSmoke;
        private readonly bool _runWeaponEnergySmoke;
        private readonly bool _runThrusterEnergySmoke;
        private readonly bool _runCruiseDriveSmoke;
        private readonly bool _runTradeLaneHardeningSmoke;
        private readonly bool _runTradeLaneDisruptionMissionSmoke;
        private readonly bool _runTradeLaneDefenseMissionSmoke;
        private readonly bool _runConvoyEscortMissionSmoke;
        private readonly bool _runConvoyRaidMissionSmoke;
        private readonly bool _runPiracyDemandSmoke;
        private readonly bool _runPlayerTargetScanSmoke;
        private readonly bool _runEconomicShipmentSmoke;
        private readonly bool _runPhase63Smoke;
        private readonly bool _runPhase64Smoke;
        private readonly bool _runPhase65Smoke;
        private readonly bool _runPhase66Smoke;
        private readonly bool _runPhase67Smoke;
        private readonly bool _runPhase68Smoke;
        private readonly bool _runPhase69Smoke;
        private readonly bool _runPhase70Smoke;
        private readonly bool _runPhase71Smoke;
        private readonly bool _runPhase72Smoke;
        private readonly bool _runPhase73Smoke;
        private readonly bool _runPhase74Smoke;
        private readonly bool _runPhase75Smoke;
        private readonly bool _runPhase76Smoke;
        private readonly bool _runPhase77Smoke;
        private readonly bool _runPhase78Smoke;
        private readonly bool _runPhase79Smoke;
        private readonly bool _runPhase80Smoke;
        private readonly bool _runPhase81Smoke;
        private readonly bool _runPhase82Smoke;
        private readonly bool _runPhase83Smoke;
        private readonly bool _runPhase84Smoke;
        private readonly bool _runPhase85Smoke;
        private readonly bool _runPhase86Smoke;
        private readonly bool _runPhase87Smoke;
        private readonly bool _runPhase88Smoke;
        private readonly bool _runPhase62Smoke;
        private readonly bool _runPhase60Smoke;
        private readonly bool _runPhase61Smoke;
        private readonly bool _runFactionDistressResponseSmoke;
        private readonly bool _runFactionCombatEscalationSmoke;
        private readonly bool _runFactionCombatDisengagementSmoke;
        private readonly bool _runFactionCombatCommunicationSmoke;
        private readonly bool _runFactionBountyRewardSmoke;
        private readonly bool _runContrabandSmoke;
        private readonly bool _runBlackMarketSmoke;
        private readonly bool _runPhase57Smoke;
        private readonly bool _runPoliceEnforcementSmoke;
        private readonly bool _runPoliceFugitiveSmoke;
        private readonly bool _runTrafficSmoke;
        // Dev-only: --lane-review [approach|enter] parks the ship in front of the
        // first trade lane of the start system for visual review of the rings.
        private readonly string _laneReviewMode;
        private bool _laneReviewApplied;
        private bool _laneReviewSystemSwitched;
        private float _laneReviewTimer;
        private readonly bool _runLootSmoke;
        private readonly bool _runCombatSalvageSmoke;
        private readonly bool _runEquipmentSalvageSmoke;
        private readonly bool _runMissionSmoke;
        private readonly bool _runFreightSmoke;
        private readonly bool _runExportSmoke;
        private readonly bool _runNavSmoke;
        private readonly bool _runDockSmoke;
        private readonly bool _runShipSmoke;
        private readonly bool _runEquipmentSmoke;
        private readonly bool _runHardpointSmoke;
        private readonly bool _runBarSmoke;
        private readonly bool _runMarketIntelligenceSmoke;
        private readonly bool _runTradePlanSmoke;
        private readonly bool _runTradeUxSmoke;
        private readonly bool _runCrossSystemTradeRouteSmoke;
        private readonly bool _runProductionMultiSystemTradeRouteSmoke;
        private readonly bool _runTradeRouteValidationSmoke;
        private readonly bool _devTradeRouteValidation;
        private readonly bool _runAllSmoke;
        private readonly bool _runPerformanceDiagnostics;
        private readonly bool _performanceAutoStation;
        private readonly bool _performanceAutoMission;
        private readonly double _performanceDurationSeconds;
        private readonly int _performanceCharacterCount;
        private readonly int _performanceVisibleCharacterCount;
        private readonly string _characterSkinningMode;
        private readonly PerformanceDiagnostics _performanceDiagnostics;
        private SaveGameManager _saveGameManager;
        private TradeRouteValidationBootstrap _tradeRouteValidationBootstrap;
        private TradeRouteValidationIdentity _tradeRouteValidationIdentity;
        private TradeRouteValidationDiagnostics _tradeRouteValidation;
        private const float FirstDockHintAutoSelectDelaySeconds = 4f;
        private float _firstDockHintElapsedSeconds = 0f;
        private bool _firstDockHintAutoSelectAttempted = false;
        private bool _firstDockHintCompleted = false;
        private string _activeMountedGunId = string.Empty;
        private WeaponType? _activeMountedGunWeaponType;
        private bool _wasUsingMountedGun = false;
        private bool _loggedNoMountedGun = false;
        private string _mountedWeaponHudName = "None Mounted";
        private string _mountedWeaponHudType = "Default: BlueDonut";
        private string _mountedWeaponHudStats = "ROF -- | EN --";
        private string _mountedWeaponHudFallback = "Fallback: WeaponSystem defaults";
        private string _mountedWeaponHudLogSignature = string.Empty;

        /// <summary>
        /// Alloc Console
        /// </summary>
        /// <returns></returns>
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        static extern bool AllocConsole();

        /// <summary>
        /// Roguelancer Game
        /// </summary>
        public RoguelancerGame(string[]? args = null) {
            _graphics = new GraphicsDeviceManager(this);
            Content.RootDirectory = "Content";
            IsMouseVisible = false;
            _graphics.PreferredBackBufferWidth = 1920;
            _graphics.PreferredBackBufferHeight = 1080;
            _graphics.IsFullScreen = false;
            this.InactiveSleepTime = TimeSpan.Zero;
            this.IsFixedTimeStep = true;
            _graphics.SynchronizeWithVerticalRetrace = true;
            this.TargetElapsedTime = TimeSpan.FromMilliseconds(16.666);

            // Initialize configuration manager
            _config = new ConfigurationManager();
            _factionManager = new FactionManager();
            _reputationManager = new ReputationManager(_factionManager);
            _factionCombatConsequences = _reputationManager.CombatConsequences;
            _runMarketSmoke = args?.Any(arg => string.Equals(arg, "--market-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runCommodityMarketSmoke = args?.Any(arg => string.Equals(arg, "--commodity-market-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runMissileSmoke = args?.Any(arg => string.Equals(arg, "--missile-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runCountermeasureSmoke = args?.Any(arg => string.Equals(arg, "--countermeasure-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runMineSmoke = args?.Any(arg => string.Equals(arg, "--mine-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runSaveSmoke = args?.Any(arg => string.Equals(arg, "--save-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runReputationSmoke = args?.Any(arg => string.Equals(arg, "--reputation-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionBribeSmoke = args?.Any(arg => string.Equals(arg, "--faction-bribe-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionAccessSmoke = args?.Any(arg => string.Equals(arg, "--faction-access-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionDockingSmoke = args?.Any(arg => string.Equals(arg, "--faction-docking-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionConsequencesSmoke = args?.Any(arg => string.Equals(arg, "--faction-consequences-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionCombatConsequencesSmoke = args?.Any(arg => string.Equals(arg, "--faction-combat-consequences-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionReputationRippleSmoke = args?.Any(arg => string.Equals(arg, "--faction-reputation-ripple-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionDispositionSmoke = args?.Any(arg => string.Equals(arg, "--faction-disposition-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runNpcFactionCombatSmoke = args?.Any(arg => string.Equals(arg, "--npc-faction-combat-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runNpcLoadoutSmoke = args?.Any(arg => string.Equals(arg, "--npc-loadout-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runWeaponProgressionSmoke = args?.Any(arg => string.Equals(arg, "--weapon-progression-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runShieldEquipmentSmoke = args?.Any(arg => string.Equals(arg, "--shield-equipment-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runCombatConsumableSmoke = args?.Any(arg => string.Equals(arg, "--combat-consumable-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runWeaponEnergySmoke = args?.Any(arg => string.Equals(arg, "--weapon-energy-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runThrusterEnergySmoke = args?.Any(arg => string.Equals(arg, "--thruster-energy-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runCruiseDriveSmoke = args?.Any(arg => string.Equals(arg, "--cruise-drive-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runTradeLaneHardeningSmoke = args?.Any(arg => string.Equals(arg, "--trade-lane-hardening-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runTradeLaneDisruptionMissionSmoke = args?.Any(arg => string.Equals(arg, "--trade-lane-disruption-mission-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runTradeLaneDefenseMissionSmoke = args?.Any(arg => string.Equals(arg, "--trade-lane-defense-mission-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runConvoyEscortMissionSmoke = args?.Any(arg => string.Equals(arg, "--convoy-escort-mission-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runConvoyRaidMissionSmoke = args?.Any(arg => string.Equals(arg, "--convoy-raid-mission-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPiracyDemandSmoke = args?.Any(arg => string.Equals(arg, "--piracy-demand-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPlayerTargetScanSmoke = args?.Any(arg => string.Equals(arg, "--player-target-scan-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runEconomicShipmentSmoke = args?.Any(arg => string.Equals(arg, "--phase59-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase63Smoke = args?.Any(arg => string.Equals(arg, "--phase63-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase64Smoke = args?.Any(arg => string.Equals(arg, "--phase64-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase65Smoke = args?.Any(arg => string.Equals(arg, "--phase65-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase66Smoke = args?.Any(arg => string.Equals(arg, "--phase66-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase67Smoke = args?.Any(arg => string.Equals(arg, "--phase67-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase68Smoke = args?.Any(arg => string.Equals(arg, "--phase68-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase69Smoke = args?.Any(arg => string.Equals(arg, "--phase69-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase70Smoke = args?.Any(arg => string.Equals(arg, "--phase70-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase71Smoke = args?.Any(arg => string.Equals(arg, "--phase71-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase72Smoke = args?.Any(arg => string.Equals(arg, "--phase72-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase73Smoke = args?.Any(arg => string.Equals(arg, "--phase73-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase74Smoke = args?.Any(arg => string.Equals(arg, "--phase74-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase75Smoke = args?.Any(arg => string.Equals(arg, "--phase75-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase76Smoke = args?.Any(arg => string.Equals(arg, "--phase76-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase77Smoke = args?.Any(arg => string.Equals(arg, "--phase77-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase78Smoke = args?.Any(arg => string.Equals(arg, "--phase78-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase79Smoke = args?.Any(arg => string.Equals(arg, "--phase79-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase80Smoke = args?.Any(arg => string.Equals(arg, "--phase80-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase81Smoke = args?.Any(arg => string.Equals(arg, "--phase81-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase82Smoke = args?.Any(arg => string.Equals(arg, "--phase82-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase83Smoke = args?.Any(arg => string.Equals(arg, "--phase83-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase84Smoke = args?.Any(arg => string.Equals(arg, "--phase84-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase85Smoke = args?.Any(arg => string.Equals(arg, "--phase85-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase86Smoke = args?.Any(arg => string.Equals(arg, "--phase86-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase87Smoke = args?.Any(arg => string.Equals(arg, "--phase87-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase88Smoke = args?.Any(arg => string.Equals(arg, "--phase88-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase62Smoke = args?.Any(arg => string.Equals(arg, "--phase62-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase60Smoke = args?.Any(arg => string.Equals(arg, "--phase60-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase61Smoke = args?.Any(arg => string.Equals(arg, "--phase61-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionDistressResponseSmoke = args?.Any(arg => string.Equals(arg, "--faction-distress-response-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionCombatEscalationSmoke = args?.Any(arg => string.Equals(arg, "--faction-combat-escalation-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionCombatDisengagementSmoke = args?.Any(arg => string.Equals(arg, "--faction-combat-disengagement-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionCombatCommunicationSmoke = args?.Any(arg => string.Equals(arg, "--faction-combat-communication-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFactionBountyRewardSmoke = args?.Any(arg => string.Equals(arg, "--faction-bounty-reward-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runContrabandSmoke = args?.Any(arg => string.Equals(arg, "--contraband-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runBlackMarketSmoke = args?.Any(arg => string.Equals(arg, "--black-market-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPhase57Smoke = args?.Any(arg => string.Equals(arg, "--phase57-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPoliceEnforcementSmoke = args?.Any(arg => string.Equals(arg, "--police-enforcement-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPoliceFugitiveSmoke = args?.Any(arg => string.Equals(arg, "--police-fugitive-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runTrafficSmoke = args?.Any(arg => string.Equals(arg, "--traffic-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            int laneReviewIndex = args == null ? -1 : Array.FindIndex(args, arg => string.Equals(arg, "--lane-review", StringComparison.OrdinalIgnoreCase));
            if (laneReviewIndex >= 0)
            {
                _laneReviewMode = laneReviewIndex + 1 < args.Length && !args[laneReviewIndex + 1].StartsWith("--") ? args[laneReviewIndex + 1].ToLowerInvariant() : "approach";
                Console.WriteLine($"[LANE-REVIEW] mode={_laneReviewMode}");
            }
            _runLootSmoke = args?.Any(arg => string.Equals(arg, "--loot-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runCombatSalvageSmoke = args?.Any(arg => string.Equals(arg, "--combat-salvage-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runEquipmentSalvageSmoke = args?.Any(arg => string.Equals(arg, "--equipment-salvage-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runMissionSmoke = args?.Any(arg => string.Equals(arg, "--mission-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runFreightSmoke = args?.Any(arg => string.Equals(arg, "--freight-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runExportSmoke = args?.Any(arg => string.Equals(arg, "--export-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runNavSmoke = args?.Any(arg => string.Equals(arg, "--nav-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runDockSmoke = args?.Any(arg => string.Equals(arg, "--dock-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runShipSmoke = args?.Any(arg => string.Equals(arg, "--ship-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runEquipmentSmoke = args?.Any(arg => string.Equals(arg, "--equipment-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runHardpointSmoke = args?.Any(arg => string.Equals(arg, "--hardpoint-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runBarSmoke = args?.Any(arg => string.Equals(arg, "--bar-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runMarketIntelligenceSmoke = args?.Any(arg => string.Equals(arg, "--market-intelligence-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runTradePlanSmoke = args?.Any(arg => string.Equals(arg, "--trade-plan-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runTradeUxSmoke = args?.Any(arg => string.Equals(arg, "--trade-ux-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runCrossSystemTradeRouteSmoke = args?.Any(arg => string.Equals(arg, "--cross-system-trade-route-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runProductionMultiSystemTradeRouteSmoke = args?.Any(arg => string.Equals(arg, "--production-multi-system-trade-route-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runTradeRouteValidationSmoke = args?.Any(arg => string.Equals(arg, "--trade-route-validation-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _devTradeRouteValidation = TradeRouteValidationBootstrap.IsRequested(args);
            _runAllSmoke = args?.Any(arg => string.Equals(arg, "--all-smoke", StringComparison.OrdinalIgnoreCase)) == true;
            _runPerformanceDiagnostics = args?.Any(arg => string.Equals(arg, "--perf-diagnostics", StringComparison.OrdinalIgnoreCase)) == true;
            _performanceAutoStation = args?.Any(arg => string.Equals(arg, "--perf-station", StringComparison.OrdinalIgnoreCase)) == true;
            _performanceAutoMission = args?.Any(arg => string.Equals(arg, "--perf-mission", StringComparison.OrdinalIgnoreCase)) == true;
            _performanceDurationSeconds = ParsePerformanceDuration(args);
            _performanceCharacterCount = ParsePerformanceCharacterCount(args);
            _performanceVisibleCharacterCount = ParsePerformanceVisibleCharacterCount(args);
            _characterSkinningMode = ParseCharacterSkinningMode(args);
            _performanceDiagnostics = new PerformanceDiagnostics(_runPerformanceDiagnostics, _performanceDurationSeconds);

            // Load game settings
            _gameSettings = GameSettings.Load();

            AllocConsole();
            Console.WriteLine("========================================");
            Console.WriteLine("    ROGUELANCER DEBUG CONSOLE");
            Console.WriteLine("========================================");
            Console.WriteLine("Game initialized. Console ready for debug output.");
            Console.WriteLine($"Online Mode: {(_gameSettings.EnableOnlineMode ? "ENABLED" : "DISABLED")}");
            Console.WriteLine();
            _graphics.ApplyChanges();

            // Initialize network manager if online mode is enabled
            if (_gameSettings.EnableOnlineMode) {
                InitializeNetworkManager();
            }
        }

        private static double ParsePerformanceDuration(string[]? args)
        {
            string? value = args?.FirstOrDefault(arg => arg.StartsWith("--perf-duration=", StringComparison.OrdinalIgnoreCase));
            if (value == null || !double.TryParse(value.Substring("--perf-duration=".Length), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double seconds))
            {
                return 0.0;
            }

            return Math.Max(0.0, seconds);
        }

        private static int ParsePerformanceCharacterCount(string[]? args)
        {
            string? value = args?.FirstOrDefault(arg => arg.StartsWith("--perf-characters=", StringComparison.OrdinalIgnoreCase));
            if (value == null || !int.TryParse(value.Substring("--perf-characters=".Length), out int count)) return 8;
            return Math.Clamp(count, 1, 16);
        }

        private static int ParsePerformanceVisibleCharacterCount(string[]? args)
        {
            string? value = args?.FirstOrDefault(arg => arg.StartsWith("--perf-visible=", StringComparison.OrdinalIgnoreCase));
            if (value == null || !int.TryParse(value.Substring("--perf-visible=".Length), out int count)) return -1;
            return Math.Clamp(count, 0, 16);
        }

        private static string ParseCharacterSkinningMode(string[]? args)
        {
            string? value = args?.FirstOrDefault(arg => arg.StartsWith("--character-skinning=", StringComparison.OrdinalIgnoreCase));
            string mode = value?.Substring("--character-skinning=".Length).Trim().ToLowerInvariant() ?? "gpu";
            return mode is "cpu" or "gpu" ? mode : "gpu";
        }

        private int RequestedStationNpcCount => _runPerformanceDiagnostics
            ? Math.Max(0, _performanceCharacterCount - 1)
            : StationBarSocial.CreateRoles().Count + StationBarSocial.CreateSecurityPosts().Count + 3;
        private bool UseSyntheticPerformancePlacement => _runPerformanceDiagnostics &&
            (_performanceCharacterCount != 8 || _performanceVisibleCharacterCount >= 0);

        private void SyncMountedGunWeaponProfile()
        {
            if (_weaponSystem == null || _playerShip?.Loadout == null)
            {
                return;
            }

            WeaponEquipmentDefinition mountedGun = _playerShip.GetPrimaryMountedGun();
            if (mountedGun == null)
            {
                _weaponSystem.SetFireAuthorization(false);
                _weaponSystem.ClearWeaponProfileOverride();
                WeaponType defaultWeaponType = _weaponSystem.CurrentWeapon;
                WeaponSystem.WeaponStats defaultStats = _weaponSystem.GetCurrentWeaponStats();

                _mountedWeaponHudName = "None Mounted";
                _mountedWeaponHudType = $"Default: {defaultWeaponType}";
                _mountedWeaponHudStats = FormatWeaponStatsSummary(defaultStats);
                _mountedWeaponHudFallback = "Fallback: WeaponSystem defaults";

                if (_wasUsingMountedGun || !_loggedNoMountedGun)
                {
                    Console.WriteLine($"[PLAYER WEAPONS] No mounted gun installed; WeaponSystem defaults active ({defaultWeaponType}).");
                    _notificationManager?.ShowMessage("No mounted guns", 2f);
                }

                _activeMountedGunId = string.Empty;
                _activeMountedGunWeaponType = null;
                _wasUsingMountedGun = false;
                _loggedNoMountedGun = true;
                _mountedWeaponHudLogSignature = "NONE";
                return;
            }

            _loggedNoMountedGun = false;

            WeaponType mappedWeaponType = ResolveMountedGunWeaponType(mountedGun, out string mappingFallbackReason);
            WeaponSystem.WeaponStats mountedStats = BuildMountedGunWeaponStats(mountedGun, mappedWeaponType, out string statsFallbackReason);
            string fallbackReason = CombineFallbackReasons(mappingFallbackReason, statsFallbackReason);
            string mountedStatsSummary = FormatWeaponStatsSummary(mountedStats);

            bool gunChanged =
                !_wasUsingMountedGun ||
                !string.Equals(_activeMountedGunId, mountedGun.Id, StringComparison.OrdinalIgnoreCase) ||
                !_activeMountedGunWeaponType.HasValue ||
                _activeMountedGunWeaponType.Value != mappedWeaponType;

            _mountedWeaponHudName = mountedGun.Name;
            _mountedWeaponHudType = $"Mapped: {mappedWeaponType}";
            _mountedWeaponHudStats = mountedStatsSummary;
            _mountedWeaponHudFallback = string.IsNullOrWhiteSpace(fallbackReason) ? string.Empty : $"Fallback: {fallbackReason}";

            string logSignature = $"{mountedGun.Id}|{mappedWeaponType}|{fallbackReason}|{mountedStatsSummary}";
            if (!string.Equals(_mountedWeaponHudLogSignature, logSignature, StringComparison.Ordinal))
            {
                string fallbackSuffix = string.IsNullOrWhiteSpace(fallbackReason) ? string.Empty : $" | {fallbackReason}";
                Console.WriteLine($"[PLAYER WEAPONS] Active mounted gun changed: {mountedGun.Name} ({mountedGun.Id}) -> {mappedWeaponType} | {mountedStatsSummary}{fallbackSuffix}");
            }

            if (gunChanged)
            {
                _notificationManager?.ShowMessage($"Mounted gun: {mountedGun.Name}", 2f);
            }

            _activeMountedGunId = mountedGun.Id;
            _weaponSystem.SetFireAuthorization(true);
            _activeMountedGunWeaponType = mappedWeaponType;
            _wasUsingMountedGun = true;
            _mountedWeaponHudLogSignature = logSignature;

            _weaponSystem.CurrentWeapon = mappedWeaponType;
            _weaponSystem.SetWeaponProfileOverride(mappedWeaponType, mountedStats);
        }

        private WeaponType ResolveMountedGunWeaponType(WeaponEquipmentDefinition mountedGun, out string fallbackReason)
        {
            fallbackReason = string.Empty;

            if (mountedGun == null)
            {
                return WeaponType.BlueDonut;
            }

            switch (mountedGun.Id?.Trim().ToLowerInvariant())
            {
                case "liberty_light_laser":
                    return WeaponType.LaserBolt;
                case "liberty_pulse_cannon":
                    return WeaponType.BlueDonut;
                case "rogue_blaster":
                    return WeaponType.BlueDonut;
            }

            if (Enum.IsDefined(typeof(WeaponType), mountedGun.WeaponType))
            {
                return mountedGun.WeaponType;
            }

            fallbackReason = $"invalid weapon mapping, using BlueDonut fallback";
            return WeaponType.BlueDonut;
        }

        private WeaponSystem.WeaponStats BuildMountedGunWeaponStats(WeaponEquipmentDefinition mountedGun, WeaponType mappedWeaponType, out string fallbackReason)
        {
            fallbackReason = string.Empty;
            WeaponSystem.WeaponStats fallback = _weaponSystem.GetWeaponStats(mappedWeaponType)
                ?? new WeaponSystem.WeaponStats
                {
                    WeaponDamage = 10f,
                    Speed = 1200f,
                    Life = 2f,
                    Range = 2400f,
                    Size = 20f,
                    Color = Color.White,
                    MuzzleFlashSize = 20f,
                    RefireRate = 0.25f,
                    EnergyCost = 10f
                };

            bool usedFallbackForField = false;
            bool hasValidDamage = IsValidPositiveStat(mountedGun?.Damage);
            bool hasValidSpeed = IsValidPositiveStat(mountedGun?.ProjectileSpeed);
            bool hasValidRefireRate = IsValidPositiveStat(mountedGun?.RefireRate);
            bool hasValidEnergyCost = IsValidPositiveStat(mountedGun?.EnergyCost);
            bool hasValidRange = IsValidPositiveStat(mountedGun?.Range);

            List<string> missingFields = new List<string>();
            if (!hasValidDamage) missingFields.Add("Damage");
            if (!hasValidSpeed) missingFields.Add("ProjectileSpeed");
            if (!hasValidRefireRate) missingFields.Add("RefireRate");
            if (!hasValidEnergyCost) missingFields.Add("EnergyCost");
            if (!hasValidRange) missingFields.Add("Range");

            float damage = hasValidDamage ? mountedGun.Damage : fallback.WeaponDamage;
            float speed = hasValidSpeed ? mountedGun.ProjectileSpeed : fallback.Speed;
            float refireRate = hasValidRefireRate ? mountedGun.RefireRate : fallback.RefireRate;
            float energyCost = hasValidEnergyCost ? mountedGun.EnergyCost : fallback.EnergyCost;
            float range = hasValidRange ? mountedGun.Range : fallback.Range;

            usedFallbackForField = missingFields.Count > 0;

            WeaponSystem.WeaponStats stats = new WeaponSystem.WeaponStats
            {
                WeaponDamage = damage,
                Speed = speed,
                Range = range,
                Life = hasValidSpeed && hasValidRange && range > 0f && speed > 0f ? range / speed : fallback.Life,
                Size = fallback.Size,
                Color = fallback.Color,
                MuzzleFlashSize = fallback.MuzzleFlashSize,
                RefireRate = refireRate,
                EnergyCost = energyCost
            };

            if (usedFallbackForField)
            {
                fallbackReason = $"used WeaponSystem defaults for missing fields: {string.Join(", ", missingFields)}";
            }

            return stats;
        }

        private static string CombineFallbackReasons(params string[] reasons)
        {
            List<string> parts = new List<string>();
            foreach (string reason in reasons)
            {
                if (!string.IsNullOrWhiteSpace(reason))
                {
                    parts.Add(reason);
                }
            }

            return string.Join("; ", parts);
        }

        private static string FormatWeaponStatsSummary(WeaponSystem.WeaponStats stats)
        {
            if (stats == null)
            {
                return "ROF -- | EN --";
            }

            string refireText = stats.RefireRate > 0f ? $"{stats.RefireRate:F2}s" : "--";
            string energyText = stats.EnergyCost > 0f ? $"{stats.EnergyCost:F0}" : "--";
            return $"ROF {refireText} | EN {energyText}";
        }

        private static bool IsValidPositiveStat(float? candidate)
        {
            return candidate.HasValue && !float.IsNaN(candidate.Value) && !float.IsInfinity(candidate.Value) && candidate.Value > 0f;
        }

        /// <summary>
        /// Initialize the network manager for multiplayer
        /// </summary>
        private async void InitializeNetworkManager() {
            _networkManager = new NetworkManager();

            // Set up event handlers
            _networkManager.OnPlayerJoined += OnRemotePlayerJoined;
            _networkManager.OnPlayerLeft += OnRemotePlayerLeft;
            _networkManager.OnPlayerStateUpdated += OnRemotePlayerStateUpdated;
            _networkManager.OnProjectileFired += OnRemoteProjectileFired;
            _networkManager.OnPlayerHit += OnRemotePlayerHit;
            _networkManager.OnPlayerDestroyed += OnRemotePlayerDestroyed;
            _networkManager.OnChatMessageReceived += OnChatMessageReceived;
            _networkManager.OnWorldInitialized += OnWorldInitialized;

            if (_gameSettings.AutoConnect) {
                Console.WriteLine($"[NETWORK] Connecting to {_gameSettings.ServerUrl}...");
                bool connected = await _networkManager.ConnectAsync(_gameSettings.PlayerName, _gameSettings.ServerUrl);

                if (connected) {
                    _notificationManager?.ShowMessage($"Connected as {_gameSettings.PlayerName}", 3f);
                    Console.WriteLine("[NETWORK] Successfully connected to server!");
                } else {
                    _notificationManager?.ShowMessage("Failed to connect to server", 3f);
                    Console.WriteLine("[NETWORK] Failed to connect to server");
                }
            }
        }

        // Network event handlers
        private void OnWorldInitialized(List<RemotePlayer> players) {
            Console.WriteLine($"[NETWORK] World initialized with {players.Count} players");
            foreach (var player in players) {
                _remotePlayers[player.PlayerId] = player;
                // Load model for remote player
                if (_playerShip?.Model != null) {
                    player.Model = _playerShip.Model;
                }
            }
        }

        private void OnRemotePlayerJoined(RemotePlayer player) {
            _remotePlayers[player.PlayerId] = player;
            _notificationManager?.ShowMessage($"{player.PlayerName} joined", 2f);

            // Load model for remote player
            if (_playerShip?.Model != null) {
                player.Model = _playerShip.Model;
            }
        }

        private void OnRemotePlayerLeft(string playerId) {
            if (_remotePlayers.TryGetValue(playerId, out var player)) {
                _notificationManager?.ShowMessage($"{player.PlayerName} left", 2f);
                _remotePlayers.Remove(playerId);
            }
        }

        private void OnRemotePlayerStateUpdated(RemotePlayer player) {
            _remotePlayers[player.PlayerId] = player;
        }

        private void OnRemoteProjectileFired(NetworkProjectile projectile) {
            // Add remote projectile to weapon system
            Console.WriteLine($"[NETWORK] Remote projectile fired by {projectile.OwnerId}");
            // You can add this to your weapon system to render remote projectiles
        }

        private void OnRemotePlayerHit(string targetPlayerId, float damage) {
            if (targetPlayerId == _networkManager?.PlayerId) {
                // We got hit! Route through shields first
                _playerShip?.ApplyCombatDamage(damage, hostile: true);
                _notificationManager?.ShowMessage($"Hit! -{damage:F0}", 1f);
            }
        }

        private void OnRemotePlayerDestroyed(string playerId) {
            if (playerId == _networkManager?.PlayerId) {
                _notificationManager?.ShowMessage("YOU WERE DESTROYED!", 5f);
            } else if (_remotePlayers.TryGetValue(playerId, out var player)) {
                _notificationManager?.ShowMessage($"{player.PlayerName} destroyed!", 2f);
            }
        }

        private void OnChatMessageReceived(string playerName, string message) {
            _notificationManager?.ShowMessage($"{playerName}: {message}", 3f);
        }

        /// <summary>
        /// Initialize
        /// </summary>
        protected override void Initialize() {
            float aspectRatio = GraphicsDevice.Viewport.AspectRatio;
            _camera = new Camera(aspectRatio);
            _playerShip = new Ship(new Vector3(500, 200, -500)); // Start near Planet Manhattan
            Window.ClientSizeChanged += OnWindowFocusChanged;
            this.Activated += OnWindowActivated;
            this.Deactivated += OnWindowDeactivated;

            _planetManager = new PlanetManager(Content, GraphicsDevice);

            // Initialize StationManager with GraphicsDevice
            _stationManager = new StationManager(Content, GraphicsDevice);

            // Load configuration files
            _config.LoadAll();

            // Get current system (default to system 1)
            SystemConfig currentSystem = _config.GetSystem(1);
            if (currentSystem != null) {
                Console.WriteLine($"[SYSTEM] Loaded: {currentSystem.Description}");

                // Load the planetary system from JSON
                string initSystemFile = $"system_{1:D2}_{currentSystem.Path}.json";
                _planetManager.LoadSystem(initSystemFile);
                foreach (var planet in _planetManager.GetPlanets()) {
                    _spaceObjects.Add(planet);
                }

                // Load stations
                try {
                    _stationManager.LoadStations(1);
                    foreach (var station in _stationManager.GetStations()) {
                        _spaceObjects.Add(station);
                        Console.WriteLine($"[STATION] Loaded: {station.Name} at {station.Position}");
                    }
                } catch (Exception ex) {
                    Console.WriteLine($"[ERROR] Failed to load stations: {ex.Message}");
                }

                // Create sun from system config
                _sun = new Sun(GraphicsDevice,
                    new Vector3(currentSystem.SunPositionX, currentSystem.SunPositionY, currentSystem.SunPositionZ),
                    scale: currentSystem.SunScale * 15.0f) // Make it 15x larger = 30,000 unit diameter!
                {
                    EmissiveColor = new Color(255, 220, 180), // Warm yellow-orange
                    EmissiveIntensity = currentSystem.SunIntensity * 3.0f // Also much brighter
                };

                Console.WriteLine($"[SUN] INITIALIZED at position: {_sun.Position}, scale: {currentSystem.SunScale * 15.0f}, intensity: {currentSystem.SunIntensity * 3.0f}");
                Console.WriteLine($"[SUN] Distance from origin: {_sun.Position.Length():F2} units");
                Console.WriteLine($"[SUN] Player will start at: (500, 200, -500) near Planet Manhattan");

                Console.WriteLine($"[PLANETS] Loaded {_planetManager.GetPlanets().Count} planets");
                foreach (var planet in _planetManager.GetPlanets()) {
                    Console.WriteLine($" - {planet.Name} at {planet.Position}");
                }

                Console.WriteLine($"[STATIONS] Loaded {_stationManager.GetStations().Count} stations");
                foreach (var station in _stationManager.GetStations()) {
                    Console.WriteLine($" - {station.Name} at {station.Position}");
                }
            } else {
                // Fallback to hardcoded sun if no system config
                _sun = new Sun(GraphicsDevice, new Vector3(5000, 2000, 3000), scale: 2000f) {
                    EmissiveColor = new Color(255, 220, 180),
                    EmissiveIntensity = 2.0f
                };
                Console.WriteLine("[SUN] Using default configuration (no system config found)");
            }

            // Populate space objects from station configs
            _spaceObjects.Add(new SpaceObject("SUN", _sun.Position, 500f));

            List<StationConfig> stations = _config.GetStationsForSystem(1);
            foreach (StationConfig stationConfig in stations) {
                var stationObject = new SpaceObject(
                    stationConfig.Description,
                    stationConfig.StartupPosition,
                    stationConfig.Radius
                );

                // Handle loading by model path OR model index
                if (!string.IsNullOrEmpty(stationConfig.ModelPath)) {
                    stationObject.ModelPath = stationConfig.ModelPath;
                } else if (stationConfig.ModelIndex > 0) {
                    ModelConfig modelConf = _config.GetModel(stationConfig.ModelIndex);
                    if (modelConf != null) {
                        stationObject.ModelPath = modelConf.Path;
                    }
                }

                _spaceObjects.Add(stationObject);
                Console.WriteLine($"[STATION] Added: {stationConfig.Description} at {stationConfig.StartupPosition}");
            }

            // Spawn NPC ships from system patrol configuration
            if (currentSystem != null && currentSystem.NpcPatrols != null) {
                SpawnNpcsFromConfig(currentSystem);
            }

            _trafficManager = new TrafficManager(_config, _npcShips, _spaceObjects, HandleNpcDestroyed);
            _trafficManager.LoadZonesForSystem(_currentSystemIndex, Console.WriteLine);

            Console.WriteLine($"[NPC SPAWN] COMPLETE: Created {_npcShips.Count} NPC ships total");
            Console.WriteLine($"[NPC SPAWN] Space objects count: {_spaceObjects.Count}");

            // Initialize Jump Hole Manager (font will be set after LoadContent)
            _jumpHoleManager = new JumpHoleManager(GraphicsDevice, null);
            _jumpHoleManager.LoadAllConfigs();
            _jumpHoleManager.LoadJumpHolesForSystem(_currentSystemIndex);
            _jumpHoleManager.OnSystemChange += HandleSystemChange;

            // Initialize Tradelane Manager (font will be set after LoadContent)
            _tradelaneManager = new TradelaneManager(GraphicsDevice, null);
            _tradelaneManager.LoadAllConfigs();
            _tradelaneManager.LoadTradelanesForSystem(_currentSystemIndex);
            _tradelaneManager.SetNpcShips(_npcShips);

            // Add jump holes as targetable space objects
            foreach (var jh in _jumpHoleManager.GetJumpHolesAsSpaceObjects()) {
                _spaceObjects.Add(jh);
                Console.WriteLine($"[JUMPHOLE] Added: {jh.Name} at {jh.Position}");
            }

            // Add tradelane entry/exit rings as targetable space objects
            foreach (var ring in _tradelaneManager.GetTradelaneSpaceObjects()) {
                _spaceObjects.Add(ring);
                Console.WriteLine($"[TRADELANE] Added: {ring.Name} at {ring.Position}");
            }

            // Phase 87: curated discoverable derelict(s) for this system.
            RefreshDerelictWrecksForSystem(_currentSystemIndex);

            // Create reference grid markers - MUCH SPARSER GRID
            int gridSize = 20000; // Expanded range but fewer markers
            int gridSpacing = 2000; // MUCH LARGER spacing (was 250, now 2000) - 8x less dense
            Color markerColor = new Color(0, 255, 255, 180); // Brighter cyan, more visible

            for (int x = -gridSize; x <= gridSize; x += gridSpacing) {
                for (int z = -gridSize; z <= gridSize; z += gridSpacing) {
                    // Add markers at multiple heights for 3D depth perception
                    _markers.Add(new Marker3D(GraphicsDevice, new Vector3(x, 0, z), markerColor, 400f)); // Ground level - larger size

                    // Add some vertical markers too (every 2nd marker instead of every 4th)
                    if ((x / gridSpacing) % 2 == 0 && (z / gridSpacing) % 2 == 0) {
                        _markers.Add(new Marker3D(GraphicsDevice, new Vector3(x, 1000, z), Color.Yellow * 0.6f, 350f)); // Higher up
                        _markers.Add(new Marker3D(GraphicsDevice, new Vector3(x, -1000, z), Color.Red * 0.5f, 350f)); // Lower down
                    }
                }
            }

            Console.WriteLine($"Created {_markers.Count} reference markers in sparse grid (spacing: {gridSpacing} units)");

            base.Initialize();
        }

        /// <summary>
        /// Spawns NPC ships based on the patrol configurations for the current system.
        /// </summary>
        /// <param name="currentSystem">The configuration of the current system.</param>
        private void SpawnNpcsFromConfig(SystemConfig currentSystem) {
            var random = new Random();
            var allShipConfigs = _config.GetAllShipConfigs();

            Console.WriteLine($"[NPC SPAWN] Starting NPC creation from system config. Patrol groups: {currentSystem.NpcPatrols.Count}");

            foreach (var patrolConfig in currentSystem.NpcPatrols) {
                if (patrolConfig == null)
                {
                    Console.WriteLine("[NPC SPAWN] ✗ WARNING: Encountered null patrol config. Skipping.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(patrolConfig.ShipDescription))
                {
                    Console.WriteLine($"[NPC SPAWN] ✗ WARNING: Patrol '{patrolConfig.Name}' has no ship description. Skipping.");
                    continue;
                }

                // Find the ship configuration that matches the description in the patrol config
                var shipConfig = allShipConfigs.Find(sc =>
                    sc != null &&
                    string.Equals(sc.Description, patrolConfig.ShipDescription, StringComparison.OrdinalIgnoreCase));

                if (shipConfig == null) {
                    Console.WriteLine($"[NPC SPAWN] ✗ ERROR: Ship configuration '{patrolConfig.ShipDescription}' not found for patrol '{patrolConfig.Name}'. Skipping.");
                    continue;
                }

                Console.WriteLine($"[NPC SPAWN] Creating {patrolConfig.Count} ships for patrol '{patrolConfig.Name}' using '{shipConfig.Description}'.");

                for (int i = 0; i < patrolConfig.Count; i++) {
                    // Create a random offset within the spawn radius
                    float spawnAngle = (float)(random.NextDouble() * 2 * Math.PI);
                    float spawnDist = (float)(random.NextDouble() * patrolConfig.SpawnRadius);
                    var spawnOffset = new Vector3(
                        (float)Math.Cos(spawnAngle) * spawnDist,
                        (float)(random.NextDouble() * 2000 - 1000), // Random height offset
                        (float)Math.Sin(spawnAngle) * spawnDist
                    );

                    var patrolCenter = new Vector3(patrolConfig.PatrolCenterX, patrolConfig.PatrolCenterY, patrolConfig.PatrolCenterZ);
                    var spawnPosition = patrolCenter + spawnOffset;
                    string factionId = FactionManager.CoalesceFactionId(shipConfig.FactionId, patrolConfig.FactionId);

                    // Create the NPC ship
                    NpcShip npc = new NpcShip(
                        $"{shipConfig.Description} {i + 1}",
                        spawnPosition,
                        patrolCenter,
                        patrolConfig.PatrolRadius,
                        patrolConfig.PatrolSpeed,
                        factionId
                    );

                    // Assign model path for later loading
                    ModelConfig model = _config.GetModel(shipConfig.ModelIndex);
                    if (model != null) {
                        npc.ModelPath = model.Path;
                        // Apply model-specific rotation corrections from ship config
                        npc.ModelRotationCorrection = shipConfig.ModelCorrectionRotation;
                    } else {
                        Console.WriteLine($"[NPC SPAWN] ✗ WARNING: Invalid model index {shipConfig.ModelIndex} for ship '{shipConfig.Description}'.");
                    }

                    npc.SetLoadout(NpcEquipmentLoadoutFactory.CreateForNpc(
                        shipConfig.Description,
                        factionId,
                        npc.ModelPath,
                        TrafficZoneBehaviorType.LawfulPatrol,
                        NpcLoadoutTier.Standard));

                    _npcShips.Add(npc);
                    _spaceObjects.Add(npc); // Add to targetable objects
                    npc.OnDestroyed += HandleNpcDestroyed; // Subscribe to the event

                    Console.WriteLine($"  ✓ Created ship: {npc.Name} at {npc.Position:F1} | Faction: {npc.FactionId}");
                }
            }
        }

        protected override void LoadContent() {
            _spriteBatch = new SpriteBatch(GraphicsDevice);

            // Load font for HUD text
            try {
                _font = Content.Load<SpriteFont>("Fonts/HudFont");
                // Draw any glyph the font lacks as '?' instead of throwing
                // mid-frame (e.g. a station or ship name with an accent).
                _font.DefaultCharacter = '?';
                Console.WriteLine("HUD Font loaded successfully!");
            } catch (Exception ex) {
                _font = null;
                Console.WriteLine($"Font not loaded: {ex.Message}");
            }

            // Initialize pixel texture
            _pixel = new Texture2D(GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });

            // Initialize player credits with enough to buy any ship
            _playerCredits = new PlayerCredits(StartingPlayerCredits); // Start with the tuned early-game bankroll

            // Initialize ship dealer
            _shipDealer = new ShipDealer(_reputationManager);
            _shipDealer.LoadShipModels(Content);
            _shipDealer.CurrentPlayerShip?.ApplyToShip(_playerShip);

            // Initialize commodity dealer
            _commodityDealer = new CommodityDealer();
            _commodityDealer.SetReputationManager(_reputationManager);
            _marketIntelligence = new MarketIntelligence(_commodityDealer.MarketManager);
            _commodityDealer.SetMarketIntelligence(_marketIntelligence);
            _tradeRouteRisk = new TradeRouteRiskManager(
                () => _commodityDealer?.MarketManager?.ElapsedMilliseconds ?? 0L,
                () => _tradelaneManager?.GetTradeLanes() ?? new List<TradeLane>());

            // Initialize equipment dealer
            _equipmentDealer = new EquipmentDealer(_reputationManager);
            MountedEquipmentRenderer.LoadContent(Content);

            // Initialize mission manager
            _missionManager = new MissionManager(
                _playerCredits,
                _notificationManager,
                _reputationManager,
                _commodityDealer?.MarketManager,
                _playerShip?.CargoHold,
                _marketIntelligence);
            _missionManager.SetRouteAuthority(new MarketRouteAuthority(_config.JumpHoles));
            _tradePlanManager = new TradePlanManager(
                _commodityDealer.MarketManager,
                _marketIntelligence,
                new MarketRouteAuthority(_config.JumpHoles),
                _playerShip?.CargoHold,
                _playerCredits);
            _commodityDealer.TransactionCompleted += HandleCommodityTransaction;
            _tradePlanManager.PlanChanged += HandleTradePlanChanged;

            // Initialize NPC weapon system
            _npcWeaponSystem = new NpcWeaponSystem(GraphicsDevice, _reputationManager);
            _npcWeaponSystem.NpcShipDamaged += HandleNpcShipDamaged;

            // Initialize mission waypoint/marker/guidance systems
            _missionWaypointSystem = new MissionWaypointSystem();
            _missionMarkerRenderer = new MissionMarkerRenderer(GraphicsDevice);
            if (_font != null) {
                _missionGuidanceHUD = new MissionGuidanceHUD(_font, _pixel);
                _missionGuidanceHUD.SetCargoHold(_playerShip?.CargoHold);
            }

            // Connect mission manager to waypoint system
            _missionManager?.SetWaypointSystem(_missionWaypointSystem);
            _missionManager?.SetReputationManager(_reputationManager);

            _npcWeaponSystem?.SetReputationManager(_reputationManager);

            // Initialize station dock UI
            if (_font != null) {
                _stationDockUI = new StationDockUI(_font, _pixel, _shipDealer, _commodityDealer, _missionManager, _reputationManager, _equipmentDealer, _tradePlanManager, GetSystemDisplayName);
                _stationDockUI.OnUndock += HandleUndock;
                _stationDockUI.OnShipPurchased += HandleShipPurchased;
                _stationShipDealerUI = new StationShipDealerUI(
                    _font,
                    _pixel,
                    _shipDealer,
                    message => _notificationManager?.ShowMessage(message, 3f));
                _stationShipDealerUI.OnShipPurchased += HandleShipPurchased;
                _stationEquipmentDealerUI = new StationEquipmentDealerUI(
                    _font,
                    _pixel,
                    _equipmentDealer,
                    message => _notificationManager?.ShowMessage(message, 3f));
                _stationCommodityTraderUI = new StationCommodityTraderUI(
                    _font,
                    _pixel,
                    _commodityDealer,
                    message => _notificationManager?.ShowMessage(message, 3f),
                    _tradePlanManager);
                _stationMissionBoardUI = new StationMissionBoardUI(
                    _font,
                    _pixel,
                    _missionManager,
                    _playerShip?.CargoHold,
                    message => _notificationManager?.ShowMessage(message, 3f),
                    _tradePlanManager,
                    show => { PlotTradePlanNavigation(show); },
                    ClearTradePlanNavigation,
                    _reputationManager);
            }

            // Load ship model
            try {
                _playerShip.Model = Content.Load<Model>("SHIPS/scimitar/Scimitar2");
                _playerShip.DisplayName = "Scimitar";
                _playerShip.ModelPath = "SHIPS/scimitar/Scimitar2";
                _playerShip.RefreshCollisionRadiusFromModel();
                Console.WriteLine("Scimitar model loaded successfully!");

                // Load wreck model
                try {
                    _wreckModel = Content.Load<Model>("MODELS/wreck");
                    Console.WriteLine("Wreck model loaded successfully!");
                } catch (Exception ex) {
                    Console.WriteLine($"Error loading wreck model: {ex.Message}");
                    // Fallback to a simple model or null if it fails
                    _wreckModel = null;
                }

                // Load models for all space objects that have a model path
                foreach (var spaceObject in _spaceObjects) {
                    if (!string.IsNullOrEmpty(spaceObject.ModelPath)) {
                        try {
                            spaceObject.Model = Content.Load<Model>(spaceObject.ModelPath);
                            Console.WriteLine($"[MODEL LOAD] ✓ SUCCESS - Loaded model '{spaceObject.ModelPath}' for {spaceObject.Name}");
                        } catch (Exception ex) {
                            Console.WriteLine($"[MODEL LOAD] ✗ ERROR - Failed to load model for {spaceObject.Name}: {ex.Message}");
                            Console.WriteLine($"[MODEL LOAD]   Attempted path: {spaceObject.ModelPath}");
                        }
                    }
                }

                // Load models for NPC ships based on their configuration
                Console.WriteLine($"[MODEL LOAD] Starting to load models for {_npcShips.Count} NPC ships");

                foreach (var npc in _npcShips) {
                    if (!string.IsNullOrEmpty(npc.ModelPath)) {
                        try {
                            npc.Model = Content.Load<Model>(npc.ModelPath);
                            Console.WriteLine($"[MODEL LOAD] ✓ SUCCESS - Loaded model '{npc.ModelPath}' for {npc.Name}");
                        } catch (Exception ex) {
                            Console.WriteLine($"[MODEL LOAD] ✗ ERROR - Failed to load model for {npc.Name}: {ex.Message}");
                            Console.WriteLine($"[MODEL LOAD]   Attempted path: {npc.ModelPath}");
                            npc.Model = _playerShip.Model; // Fallback to player model
                            Console.WriteLine($"[MODEL LOAD]   Using fallback (player model)");
                        }
                    } else {
                        Console.WriteLine($"[MODEL LOAD] ✗ SKIPPED - No model path defined for {npc.Name}, using fallback.");
                        npc.Model = _playerShip.Model;
                    }
                }
                Console.WriteLine($"[MODEL LOAD] COMPLETE - Loaded models for {_npcShips.Count} NPC ships!");
            } catch (Exception ex) {
                Console.WriteLine($"Error loading model: {ex.Message}");
                Console.WriteLine("Make sure the FBX file is added to the Content Pipeline.");
            }

            // Phase 1 station geometry uses the existing local texture set.
            // Character GLBs are loaded lazily on F10 so normal space startup
            // does not pay the prototype's CPU-skinning asset cost.
            _stationTestScene = new StationTestScene();
            _stationTestScene.LoadContent(Content, GraphicsDevice);
            _stationTestScene.RefreshParkedShip(_playerShip);
            _stationCharacterCamera = new CharacterCamera(GraphicsDevice);
            _stationCharacterEffect = new BasicEffect(GraphicsDevice) {
                TextureEnabled = true,
                LightingEnabled = true,
                VertexColorEnabled = false,
            };
            try
            {
                if (_characterSkinningMode == "cpu") throw new InvalidOperationException("CPU skinning selected by --character-skinning=cpu.");
                _stationCharacterSkinningEffect = Content.Load<Effect>("CharacterSkinning");
                Console.WriteLine("[CHARACTER SKINNING] GPU effect loaded; GPU skinning is the preferred station path.");
            }
            catch (Exception ex)
            {
                _stationCharacterSkinningEffect = null;
                Console.WriteLine($"[CHARACTER SKINNING] GPU effect unavailable; using CPU fallback: {ex}");
            }

            // Initialize StationManager with GraphicsDevice and load stations
            _stationManager = new StationManager(Content, GraphicsDevice);
            try {
                _stationManager.LoadStations(_currentSystemIndex);
            } catch (Exception ex) {
                Console.WriteLine($"Failed to load stations: {ex.Message}");
            }

            _economicShipments = new EconomicShipmentManager(
                _commodityDealer.MarketManager,
                () => _stationManager?.GetStations() ?? new List<Station>(),
                npc => _missionWorldManager?.IsMissionOwnedNpc(npc) == true);
            _economicShipments.ConfigureRiskManager(_tradeRouteRisk);
            _trafficManager?.ConfigureEconomicShipments(_economicShipments, Console.WriteLine);
            _rogueSmuggling = new RogueSmugglingManager(
                _commodityDealer.MarketManager,
                () => _stationManager?.GetStations() ?? new List<Station>(),
                () => _trafficManager?.ConfiguredRogueSmugglingRoutes ?? Array.Empty<TrafficZoneConfig>());
            _trafficManager?.ConfigureRogueSmuggling(_rogueSmuggling, Console.WriteLine);

            // Load sun content
            _sun.LoadContent(Content);

            // Create starfield with multiple layers for parallax effect
            _starfield = new Starfield(GraphicsDevice, new int[] { 7000, 2000, 1000 }); // Far, mid, near layers

            // Create engine glow effect
            _engineGlow = new EngineGlow(GraphicsDevice);

            // Initialize engine trail
            _engineTrail = new EngineTrail(GraphicsDevice);

            // Initialize cruise sparks (firefly effect during charge)
            _cruiseSparks = new CruiseSparks(GraphicsDevice);

            // Initialize charge particles (energy buildup while charging beam weapon)
            _chargeParticles = new ChargeParticles(GraphicsDevice);

            // Initialize explosion particles (ship destruction effects)
            _explosionParticles = new ExplosionParticles(GraphicsDevice);

            // Initialize damage smoke particles
            _damageSmokeParticles = new DamageSmokeParticles(GraphicsDevice);

            // Initialize hit impact particles (weapon hit effects)
            _hitImpactParticles = new HitImpactParticles(GraphicsDevice);

            // Initialize weapon system (blasters)
            _weaponSystem = new WeaponSystem(GraphicsDevice);
            _weaponSystem.SetWeaponEnergySystem(_playerShip.WeaponEnergy);

            // Initialize missile system (mounted launchers)
            _missileSystem = new MissileSystem(GraphicsDevice);
            _missileSystem.MissileSpoofed += HandleMissileSpoofed;

            // Initialize countermeasure system (mounted countermeasure droppers)
            _countermeasureSystem = new CountermeasureSystem(GraphicsDevice);

            // Initialize mine system (mounted mine droppers)
            _mineSystem = new MineSystem(GraphicsDevice);

            // Initialize police scan system
            _policeScanSystem = new PoliceScanSystem();

            // Initialize motion trail
            _motionTrail = new MotionTrail(GraphicsDevice);

            // Initialize notification manager
            _notificationManager = new NotificationManager(_font, GraphicsDevice.Viewport);
            _policeFugitiveManager = new PoliceFugitiveManager(
                _reputationManager,
                message => _notificationManager?.ShowMessage(message, 3f));
            _policeScanSystem?.SetFugitiveManager(_policeFugitiveManager);
            _policeContrabandStopCoordinator = new PoliceContrabandStopCoordinator();
            if (_trafficManager != null)
                _trafficManager.FugitiveManager = _policeFugitiveManager;
            _reputationManager.OnReputationChanged += HandleReputationChanged;
            _reputationManager.OnTemporaryHostilityChanged += HandleTemporaryHostilityChanged;
            // Phase 76: one bounded observer of Liberty Police attention
            // transitions. It is stateless, so new-game and save/load
            // initialization are silent without any rebaseline step.
            _policeAttentionTransitionNotifier = new PoliceAttentionTransitionNotifier(
                _reputationManager,
                message => _notificationManager?.ShowMessage(message, 3f));
            _factionBountyRewards = new FactionBountyRewardService(
                _reputationManager,
                _playerCredits,
                message => _notificationManager?.ShowMessage(message, 3f),
                ship => _npcShips.Contains(ship));
            _lootManager = new LootManager(
                GraphicsDevice,
                null,
                _font,
                _pixel,
                new CombatSalvageService(),
                () => _spaceObjects);
            _lootManager.ConfigureEconomicCargoCallbacks(
                npc => _economicShipments?.GetDestructionSalvage(npc) ?? _rogueSmuggling?.GetDestructionSalvage(npc),
                (npc, commodityId, quantity) =>
                {
                    int economicQuantity = _economicShipments?.ConsumeDestructionSalvage(npc, commodityId, quantity) ?? 0;
                    return economicQuantity > 0
                        ? economicQuantity
                        : _rogueSmuggling?.ConsumeDestructionSalvage(npc, commodityId, quantity) ?? 0;
                },
                (npc, commodityId, quantity) => _missionWorldManager?.GetEconomicMissionCargoDrop(npc, commodityId, quantity),
                drop => _missionWorldManager?.NotifyMissionCargoDropUnavailable(drop));
            _trafficManager?.ConfigureContrabandEnforcement(
                target =>
                {
                    if (_rogueSmuggling?.TryGetManifestSnapshot(target, out NpcCargoManifestSnapshot smugglingCargo) == true)
                        return smugglingCargo;

                    if (_economicShipments?.TryGetManifestSnapshot(target, out NpcCargoManifestSnapshot economicCargo) == true)
                        return economicCargo;

                    return NpcCargoManifestSnapshot.NoRegisteredCargo();
                },
                () => _lootManager?.ActivePods ?? Array.Empty<CargoPod>(),
                (enforcer, pod) => _lootManager?.TrySeizeContrabandPodForNpc(enforcer, pod) ?? 0);
            _playerShip.SetNotificationManager(_notificationManager);
            _playerShip.SetExplosionSystem(_explosionParticles);
            _playerShip.SetDamageSmokeSystem(_damageSmokeParticles);
            _stationDockUI?.SetNotificationManager(_notificationManager);
            _stationDockUI?.SetFugitivePursuitResolver(factionId =>
                string.Equals(FactionManager.NormalizeFactionId(factionId), FactionManager.LibertyPolice, StringComparison.OrdinalIgnoreCase) &&
                _policeFugitiveManager?.IsActive == true);
            _missionWorldManager = new MissionWorldManager(
                _missionManager,
                _missionWaypointSystem,
                _playerShip,
                _npcShips,
                _spaceObjects,
                () => _stationManager?.GetStations() ?? new List<Station>(),
                HandleNpcDestroyed,
                _commodityDealer?.MarketManager,
                _marketIntelligence,
                () => _tradelaneManager?.GetTradeLanes() ?? new List<TradeLane>(),
                (position, difficulty, missionId) => _trafficManager?.RequestTradeLaneSecurityResponse(position, difficulty, missionId),
                npc =>
                {
                    _tradelaneManager?.EjectNpcFromTransit(npc);
                    _npcWeaponSystem?.RemoveNpc(npc);
                    _trafficManager?.UnregisterMissionNpc(npc);
                },
                npc => _trafficManager?.RegisterMissionNpc(npc),
                 npc => _tradelaneManager?.EjectNpcFromTransit(npc),
                 missionId => _lootManager?.ReleaseMissionCargoAttribution(missionId));
            _missionWorldManager.SetEconomicShipmentManager(_economicShipments);
            _missionManager?.SetEconomicShipmentManager(_economicShipments);
            _missionManager?.SetTradeRouteRiskManager(_tradeRouteRisk);
            _piracyDemand = new PirateCargoDemandService(
                _npcShips,
                _reputationManager,
                npc => _missionWorldManager?.IsMissionOwnedNpc(npc) == true,
                (trader, commodityId, quantity) => _lootManager?.SpawnExtortionCargo(
                    trader, commodityId, quantity, out _, Console.WriteLine) ?? 0,
                (trader, threatPosition) => _trafficManager?.MarkNpcFleeing(trader, threatPosition, Console.WriteLine) == true,
                (trader, player, sourceId) => _trafficManager?.DistressResponse.ProcessPlayerCrime(trader, player, sourceId) ?? default,
                (response, trader, player) =>
                {
                    if ((response.WaveSpawned || response.AssistedShipCount > 0) && _policeFugitiveManager != null)
                        _policeFugitiveManager.BeginPursuit(player, "Police response to pirate cargo demand", Console.WriteLine);
                },
                _trafficManager?.CombatCommunication,
                Console.WriteLine,
                npc => _economicShipments?.GetManifest(npc),
                npc => _missionWorldManager?.IsPiracyDemandAllowed(npc) == true,
                (npc, commodityId) => _missionWorldManager?.IsInterdictionDemandCommodity(npc, commodityId) == true,
                npc => _economicShipments?.ActiveShipments
                    .FirstOrDefault(shipment => shipment?.Trader == npc)
                    ?.ActiveSecurityEscortCount ?? 0,
                // Phase 86: resolution feedback (including the dynamic
                // surrender quantity formerly retained in HudText) travels
                // through the existing notification path exactly once per
                // authoritative resolution. Nothing is retained.
                message => _notificationManager?.ShowMessage(message, 3f));
            _piracyDemand.DemandResolved += result => _economicShipments?.RecordPiracyDemandResult(result);
            _npcPirateCargoDemand = new NpcPirateCargoDemandService(
                _npcShips,
                _reputationManager,
                player => _stationDockUI?.IsDocked == true,
                () => _policeContrabandStopCoordinator?.ActiveOwner != null ||
                    _policeFugitiveManager?.IsActive == true,
                npc => _missionWorldManager?.IsMissionOwnedNpc(npc) == true,
                (demander, threatPosition) => _trafficManager?.MarkNpcFleeing(demander, threatPosition, Console.WriteLine) == true,
                (demander, commodityId, quantity) => _lootManager?.SpawnStolenCargo(
                    demander, commodityId, quantity, out _, Console.WriteLine) ?? 0,
                Console.WriteLine,
                message => _notificationManager?.ShowMessage(message, 3f));
            _pirateDemandHail = new PirateDemandHailPresentation(_npcPirateCargoDemand);
            _playerTargetScan = new PlayerTargetScanService(
                _npcShips,
                _factionManager,
                target =>
                {
                    if (_missionWorldManager?.TryGetPlayerScanCargo(target, out NpcCargoManifestSnapshot missionCargo) == true)
                        return missionCargo;

                    if (_rogueSmuggling?.TryGetManifestSnapshot(target, out NpcCargoManifestSnapshot smugglingCargo) == true)
                        return smugglingCargo;

                    if (_trafficManager?.AmbientPirateRaids.TryGetHaulSnapshot(target, out NpcCargoManifestSnapshot rogueHaul) == true)
                        return rogueHaul;

                    if (_piracyDemand?.TryGetAuthoritativeManifestSnapshot(target, out NpcCargoManifestSnapshot traderCargo) == true)
                        return traderCargo;

                    return NpcCargoManifestSnapshot.NoRegisteredCargo();
                },
                target => _rogueSmuggling?.TryGetRouteInfo(target, out PlayerTargetScanRouteInfo smugglingRoute) == true
                    ? smugglingRoute
                    : _economicShipments?.TryGetRouteInfo(target, out PlayerTargetScanRouteInfo routeInfo) == true
                        ? routeInfo
                        : null);
            _lootManager.ConfigureMissionCargoCallbacks(
                npc => _missionWorldManager?.GetMissionCargoDrop(npc),
                pod => _missionWorldManager?.NotifyMissionCargoPodSpawned(pod),
                (pod, quantity) => _missionWorldManager?.NotifyMissionCargoPodCollected(pod, quantity),
                (pod, quantity) => _missionWorldManager?.NotifyMissionCargoPodExpired(pod, quantity),
                drop => _missionWorldManager?.NotifyMissionCargoDropUnavailable(drop));
            _trafficManager?.ConfigureAmbientPirateLoot(_lootManager);
            _missionManager?.SetWorldManager(_missionWorldManager);
            _policeScanSystem?.SetMissionManager(_missionManager);
            if (_npcWeaponSystem != null)
                _npcWeaponSystem.TradeLaneTargetResolver = npc => _missionWorldManager?.GetTradeLaneAttackTarget(npc);
            if (_trafficManager != null)
                _trafficManager.MissionTargetResolver = npc => _missionWorldManager?.GetConvoyCombatTarget(npc);
            _stationDockUI?.SetMissionWorldManager(_missionWorldManager);
            if (_performanceAutoMission)
            {
                StartPerformanceMission();
            }
            _trafficManager?.SetContent(Content);

            // Re-initialize JumpHoleManager with font now that it's loaded
            if (_jumpHoleManager != null) {
                _jumpHoleManager = new JumpHoleManager(GraphicsDevice, _font);
                _jumpHoleManager.LoadAllConfigs();
                _jumpHoleManager.LoadJumpHolesForSystem(_currentSystemIndex);
                _jumpHoleManager.OnSystemChange += HandleSystemChange;
            }

            // Re-initialize TradelaneManager with font and load models
            if (_tradelaneManager != null) {
                _tradelaneManager = new TradelaneManager(GraphicsDevice, _font);
                _tradelaneManager.LoadAllConfigs();
                _tradelaneManager.LoadTradelanesForSystem(_currentSystemIndex);
                _tradelaneManager.LoadContent(Content);
                _tradelaneManager.SetNpcShips(_npcShips);
            }

            // Initialize system map overlay
            _systemMap = new SystemMap(GraphicsDevice, _font);

            // Initialize full-route GOTO autopilot and wire it to the ship
            _gotoAutopilot = new GotoAutopilot();
            _gotoAutopilot.Initialize(
                _playerShip,
                _tradelaneManager,
                _jumpHoleManager,
                _stationManager.GetStations(),
                _spaceObjects,
                _npcShips,
                _notificationManager,
                GraphicsDevice,
                _font,
                _reputationManager);
            _gotoAutopilot.OnDockingComplete += HandleDockingCompleted;
            _gotoAutopilot.SetFugitivePursuitResolver(factionId =>
                string.Equals(FactionManager.NormalizeFactionId(factionId), FactionManager.LibertyPolice, StringComparison.OrdinalIgnoreCase) &&
                _policeFugitiveManager?.IsActive == true);
            _playerShip.SetGotoAutopilot(_gotoAutopilot);

            _saveGameManager = new SaveGameManager(
                _devTradeRouteValidation ? TradeRouteValidationBootstrap.GetValidationSavePath() : null);
            _performanceDiagnostics.LogGraphicsConfiguration(this, _graphics, "initial");
            if (_devTradeRouteValidation)
            {
                InitializeTradeRouteValidation();
            }
            if (_runAllSmoke)
            {
                var result = RunAllSmokeTests();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runSaveSmoke)
            {
                var result = RunSaveSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runReputationSmoke)
            {
                var result = RunReputationSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionBribeSmoke)
            {
                var result = RunFactionBribeSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionAccessSmoke)
            {
                var result = RunFactionAccessSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionDockingSmoke)
            {
                var result = RunFactionDockingSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionConsequencesSmoke)
            {
                var result = RunFactionConsequencesSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionCombatConsequencesSmoke)
            {
                var result = RunFactionCombatConsequencesSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionReputationRippleSmoke)
            {
                var result = RunFactionReputationRippleSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionDispositionSmoke)
            {
                var result = RunFactionDispositionSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runNpcFactionCombatSmoke)
            {
                var result = RunNpcFactionCombatSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runNpcLoadoutSmoke)
            {
                var result = RunNpcLoadoutSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runWeaponProgressionSmoke)
            {
                var result = RunWeaponProgressionSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runShieldEquipmentSmoke)
            {
                var result = RunShieldEquipmentSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runCombatConsumableSmoke)
            {
                var result = RunCombatConsumableSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runWeaponEnergySmoke)
            {
                var result = RunWeaponEnergySmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runThrusterEnergySmoke)
            {
                var result = RunThrusterEnergySmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runCruiseDriveSmoke)
            {
                var result = RunCruiseDriveSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runTradeLaneHardeningSmoke)
            {
                var result = RunTradeLaneHardeningSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runTradeLaneDisruptionMissionSmoke)
            {
                var result = RunTradeLaneDisruptionMissionSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runTradeLaneDefenseMissionSmoke)
            {
                var result = RunTradeLaneDefenseMissionSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runConvoyEscortMissionSmoke)
            {
                var result = RunConvoyEscortMissionSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runConvoyRaidMissionSmoke)
            {
                var result = RunConvoyRaidMissionSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPiracyDemandSmoke)
            {
                var result = RunPiracyDemandSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPlayerTargetScanSmoke)
            {
                var result = RunPlayerTargetScanSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase60Smoke)
            {
                var result = RunPhase60SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase62Smoke)
            {
                var result = RunPhase62SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase63Smoke)
            {
                var result = RunPhase63SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase64Smoke)
            {
                var result = RunPhase64SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase65Smoke)
            {
                var result = RunPhase65SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase66Smoke)
            {
                var result = RunPhase66SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase67Smoke)
            {
                var result = RunPhase67SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase68Smoke)
            {
                var result = RunPhase68SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase69Smoke)
            {
                var result = RunPhase69SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase70Smoke)
            {
                var result = RunPhase70SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase71Smoke)
            {
                var result = RunPhase71SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase72Smoke)
            {
                var result = RunPhase72SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase73Smoke)
            {
                var result = RunPhase73SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase74Smoke)
            {
                var result = RunPhase74SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase75Smoke)
            {
                var result = RunPhase75SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase76Smoke)
            {
                var result = RunPhase76SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase77Smoke)
            {
                var result = RunPhase77SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase78Smoke)
            {
                var result = RunPhase78SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase79Smoke)
            {
                var result = RunPhase79SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase80Smoke)
            {
                var result = RunPhase80SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase81Smoke)
            {
                var result = RunPhase81SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase82Smoke)
            {
                var result = RunPhase82SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase83Smoke)
            {
                var result = RunPhase83SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase84Smoke)
            {
                var result = RunPhase84SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase85Smoke)
            {
                var result = RunPhase85SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase86Smoke)
            {
                var result = RunPhase86SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase87Smoke)
            {
                var result = RunPhase87SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase88Smoke)
            {
                var result = RunPhase88SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPhase61Smoke)
            {
                var result = RunPhase61SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionDistressResponseSmoke)
            {
                var result = RunFactionDistressResponseSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionCombatEscalationSmoke)
            {
                var result = RunFactionCombatEscalationSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionCombatDisengagementSmoke)
            {
                var result = RunFactionCombatDisengagementSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionCombatCommunicationSmoke)
            {
                var result = RunFactionCombatCommunicationSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFactionBountyRewardSmoke)
            {
                var result = RunFactionBountyRewardSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPoliceEnforcementSmoke)
            {
                var result = RunPoliceEnforcementSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runPoliceFugitiveSmoke)
            {
                var result = RunPoliceFugitiveSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runLootSmoke)
            {
                var result = RunLootSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runCombatSalvageSmoke)
            {
                var result = RunCombatSalvageSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runEquipmentSalvageSmoke)
            {
                var result = RunEquipmentSalvageSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runMissionSmoke)
            {
                var result = RunMissionSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runFreightSmoke)
            {
                var result = RunFreightSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runExportSmoke)
            {
                var result = RunExportSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runNavSmoke)
            {
                var result = RunNavSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runDockSmoke)
            {
                var result = RunDockSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runShipSmoke)
            {
                var result = RunShipSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runEquipmentSmoke)
            {
                var result = RunEquipmentSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runHardpointSmoke)
            {
                var result = RunHardpointSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runBarSmoke)
            {
                var result = RunBarSocialSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runMarketIntelligenceSmoke)
            {
                var result = RunMarketIntelligenceSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runTradePlanSmoke)
            {
                var result = RunTradePlanSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runTradeUxSmoke)
            {
                var result = RunTradeUxSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runCrossSystemTradeRouteSmoke)
            {
                var result = RunCrossSystemTradeRouteSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runProductionMultiSystemTradeRouteSmoke)
            {
                var result = RunProductionMultiSystemTradeRouteSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else if (_runTradeRouteValidationSmoke)
            {
                var result = RunTradeRouteValidationSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
            else
            {
                TryAutoLoadSavedGame();
            }

            if (_runMarketSmoke)
            {
                var result = RunMarketSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runCommodityMarketSmoke)
            {
                var result = RunCommodityMarketSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runMissileSmoke)
            {
                var result = RunMissileSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runCountermeasureSmoke)
            {
                var result = RunCountermeasureSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runMineSmoke)
            {
                var result = RunMineSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runContrabandSmoke)
            {
                var result = RunContrabandSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runBlackMarketSmoke)
            {
                var result = RunBlackMarketSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runPhase57Smoke)
            {
                var result = RunPhase57SmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runEconomicShipmentSmoke)
            {
                var result = RunEconomicShipmentSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }

            if (_runTrafficSmoke)
            {
                var result = RunTrafficSmokeTest();
                Environment.Exit(result.Failed == 0 ? 0 : 1);
            }
        }

        private (int Passed, int Failed) RunAllSmokeTests()
        {
            int suitesPassed = 0;
            int suitesFailed = 0;

            RunAllSmokeSuite("save smoke", RunSaveSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("reputation smoke", RunReputationSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction bribe smoke", RunFactionBribeSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction access smoke", RunFactionAccessSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction docking smoke", RunFactionDockingSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction consequences smoke", RunFactionConsequencesSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction combat consequences smoke", RunFactionCombatConsequencesSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction reputation ripple smoke", RunFactionReputationRippleSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction disposition smoke", RunFactionDispositionSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("NPC faction combat smoke", RunNpcFactionCombatSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("NPC loadout smoke", RunNpcLoadoutSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("weapon progression smoke", RunWeaponProgressionSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("shield equipment smoke", RunShieldEquipmentSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("combat consumable smoke", RunCombatConsumableSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("weapon energy smoke", RunWeaponEnergySmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("thruster energy smoke", RunThrusterEnergySmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("cruise drive smoke", RunCruiseDriveSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("trade lane hardening smoke", RunTradeLaneHardeningSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("trade-lane disruption mission smoke", RunTradeLaneDisruptionMissionSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("trade-lane defense mission smoke", RunTradeLaneDefenseMissionSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("convoy escort mission smoke", RunConvoyEscortMissionSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("convoy raid mission smoke", RunConvoyRaidMissionSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("piracy demand smoke", RunPiracyDemandSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("player target scan smoke", RunPlayerTargetScanSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 59 economic shipment smoke", RunEconomicShipmentSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 62 adaptive routing smoke", RunPhase62SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 63 trade route risk smoke", RunPhase63SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 64 shipment interdiction smoke", RunPhase64SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 65 shipment security smoke", RunPhase65SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 66 ambient pirate raid smoke", RunPhase66SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 67 Rogue loot delivery smoke", RunPhase67SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 68 Rogue smuggling traffic smoke", RunPhase68SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 69 lawful contraband interdiction smoke", RunPhase69SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 70 player contraband interdiction smoke", RunPhase70SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 71 lawful contraband stop and compliance smoke", RunPhase71SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 72 lawful contraband stop UX persistence smoke", RunPhase72SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 73 player smuggling contracts smoke", RunPhase73SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 74 repeat-smuggler escalation smoke", RunPhase74SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 75 law-enforcement reputation readability smoke", RunPhase75SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 76 police attention transition notifications smoke", RunPhase76SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 77 fugitive docking restrictions smoke", RunPhase77SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 78 lawful fugitive surrender smoke", RunPhase78SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 79 surrender fire cessation smoke", RunPhase79SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 80 surrender flight-state normalization smoke", RunPhase80SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 81 NPC pirate cargo demand smoke", RunPhase81SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 82 pirate haul recovery and provenance smoke", RunPhase82SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 83 pirate demand hail smoke", RunPhase83SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 84 pirate hail input and response smoke", RunPhase84SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 85 pirate demand presentation cleanup smoke", RunPhase85SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 86 spaceflight encounter HUD state cleanup smoke", RunPhase86SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 87 discoverable derelict salvage smoke", RunPhase87SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 88 multi-system derelict exploration smoke", RunPhase88SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction distress response smoke", RunFactionDistressResponseSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction combat escalation smoke", RunFactionCombatEscalationSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction combat disengagement smoke", RunFactionCombatDisengagementSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction combat communication smoke", RunFactionCombatCommunicationSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("faction bounty reward smoke", RunFactionBountyRewardSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("police enforcement smoke", RunPoliceEnforcementSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("police fugitive smoke", RunPoliceFugitiveSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("market smoke", RunMarketSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("commodity market smoke", RunCommodityMarketSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("missile smoke", RunMissileSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("countermeasure smoke", RunCountermeasureSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("mine smoke", RunMineSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("contraband smoke", RunContrabandSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("black market smoke", RunBlackMarketSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 57 stolen cargo smoke", RunPhase57SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("traffic smoke", RunTrafficSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("loot smoke", RunLootSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("combat salvage smoke", RunCombatSalvageSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("equipment salvage smoke", RunEquipmentSalvageSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("mission smoke", RunMissionSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("freight smoke", RunFreightSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 60 shortage supply smoke", RunPhase60SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("phase 61 market consumption smoke", RunPhase61SmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("export smoke", RunExportSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("nav smoke", RunNavSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("dock smoke", RunDockSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("ship smoke", RunShipSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("equipment smoke", RunEquipmentSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("hardpoint smoke", RunHardpointSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("bar social smoke", RunBarSocialSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("market intelligence smoke", RunMarketIntelligenceSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("trade plan smoke", RunTradePlanSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("trade UX smoke", RunTradeUxSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("cross-system trade route smoke", RunCrossSystemTradeRouteSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("production multi-system trade route smoke", RunProductionMultiSystemTradeRouteSmokeTest, ref suitesPassed, ref suitesFailed);
            RunAllSmokeSuite("trade route validation bootstrap smoke", RunTradeRouteValidationSmokeTest, ref suitesPassed, ref suitesFailed);

            Console.WriteLine($"[ALL SMOKE] RESULT: {suitesPassed} suites passed, {suitesFailed} failed");
            return (suitesPassed, suitesFailed);
        }

        private static void RunAllSmokeSuite(string suiteName, Func<(int Passed, int Failed)> suiteRunner, ref int suitesPassed, ref int suitesFailed)
        {
            Console.WriteLine($"[ALL SMOKE] Running {suiteName}...");
            var result = suiteRunner();

            if (result.Failed == 0)
            {
                suitesPassed++;
                Console.WriteLine($"[ALL SMOKE] PASS {suiteName}");
                return;
            }

            suitesFailed++;
            Console.WriteLine($"[ALL SMOKE] FAIL {suiteName}: {result.Passed} passed, {result.Failed} failed");
        }

        private (int Passed, int Failed) RunMarketSmokeTest()
        {
            if (_stationManager == null)
            {
                Console.WriteLine("[MARKET SMOKE] Skipped: station manager not ready.");
                return (0, 1);
            }

            try
            {
                var harness = new MarketSmokeTest(_stationManager.GetStations(), _font, _pixel);
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MARKET SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunCommodityMarketSmokeTest()
        {
            try
            {
                var harness = new CommodityMarketSmokeTest(_stationManager?.GetStations());
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[COMMODITY MARKET SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunMissileSmokeTest()
        {
            try
            {
                var harness = new MissileSmokeTest(GraphicsDevice);
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MISSILE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunCountermeasureSmokeTest()
        {
            try
            {
                var harness = new CountermeasureSmokeTest(GraphicsDevice);
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[COUNTERMEASURE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunMineSmokeTest()
        {
            try
            {
                var harness = new MineSmokeTest(GraphicsDevice);
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MINE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunSaveSmokeTest()
        {
            try
            {
                var harness = new SaveSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SAVE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunReputationSmokeTest()
        {
            try
            {
                return new ReputationSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[REPUTATION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionBribeSmokeTest()
        {
            try
            {
                return new FactionBribeSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION BRIBE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionAccessSmokeTest()
        {
            try
            {
                return new FactionAccessSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION ACCESS SMOKE] FATAL: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionDockingSmokeTest()
        {
            try
            {
                return new FactionDockingAccessSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION DOCKING ACCESS SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionConsequencesSmokeTest()
        {
            try
            {
                return new FactionConsequencesSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION CONSEQUENCES SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionCombatConsequencesSmokeTest()
        {
            try
            {
                return new FactionCombatConsequencesSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION COMBAT CONSEQUENCES SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionReputationRippleSmokeTest()
        {
            try
            {
                return new FactionReputationRippleSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION REPUTATION RIPPLE SMOKE] ERROR: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionDispositionSmokeTest()
        {
            try
            {
                return new FactionDispositionSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION DISPOSITION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunNpcFactionCombatSmokeTest()
        {
            try
            {
                return new NpcFactionCombatSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[NPC FACTION COMBAT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunNpcLoadoutSmokeTest()
        {
            try
            {
                return new NpcLoadoutSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[NPC LOADOUT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunWeaponProgressionSmokeTest()
        {
            try
            {
                return new WeaponProgressionSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WEAPON PROGRESSION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunShieldEquipmentSmokeTest()
        {
            try
            {
                return new ShieldEquipmentSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SHIELD EQUIPMENT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunCombatConsumableSmokeTest()
        {
            try
            {
                return new CombatConsumableSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[COMBAT CONSUMABLE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunWeaponEnergySmokeTest()
        {
            try
            {
                return new WeaponEnergySmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WEAPON ENERGY SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunThrusterEnergySmokeTest()
        {
            try
            {
                return new ThrusterEnergySmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[THRUSTER ENERGY SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunCruiseDriveSmokeTest()
        {
            try
            {
                return new CruiseDriveSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CRUISE DRIVE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunTradeLaneHardeningSmokeTest()
        {
            try
            {
                return new TradeLaneHardeningSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TRADE LANE HARDENING SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunTradeLaneDisruptionMissionSmokeTest()
        {
            try
            {
                return new TradeLaneDisruptionMissionSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TRADE-LANE DISRUPTION MISSION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunTradeLaneDefenseMissionSmokeTest()
        {
            try
            {
                return new TradeLaneDefenseMissionSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TRADE-LANE DEFENSE MISSION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunConvoyEscortMissionSmokeTest()
        {
            try
            {
                return new ConvoyEscortMissionSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CONVOY ESCORT MISSION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunConvoyRaidMissionSmokeTest()
        {
            try
            {
                return new ConvoyRaidMissionSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CONVOY RAID MISSION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPiracyDemandSmokeTest()
        {
            try
            {
                return new PiracyDemandSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PIRACY DEMAND SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPlayerTargetScanSmokeTest()
        {
            try
            {
                return new PlayerTargetScanSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PLAYER TARGET SCAN SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunEconomicShipmentSmokeTest()
        {
            try
            {
                return new EconomicShipmentSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 59 ECONOMY SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase62SmokeTest()
        {
            try
            {
                return new AdaptiveTraderRoutingSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 62 ADAPTIVE ROUTING SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase63SmokeTest()
        {
            try
            {
                return new TradeRouteRiskSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 63 TRADE ROUTE RISK SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase64SmokeTest()
        {
            try
            {
                return new ShipmentInterdictionSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 64 SHIPMENT INTERDICTION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase65SmokeTest()
        {
            try
            {
                return new Phase65ShipmentSecuritySmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 65 SHIPMENT SECURITY SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase66SmokeTest()
        {
            try
            {
                return new Phase66AmbientPirateRaidSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 66 AMBIENT PIRATE RAID SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase67SmokeTest()
        {
            try
            {
                return new Phase67RogueLootDeliverySmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 67 ROGUE LOOT DELIVERY SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase68SmokeTest()
        {
            try
            {
                (bool liveSuccess, string liveReason) = RunLivePhase68ProductionProof();
                Console.WriteLine(liveSuccess
                    ? "[PHASE 68 ROGUE SMUGGLING TRAFFIC SMOKE] PASS live TrafficManager carrier delivered canonical contraband"
                    : $"[PHASE 68 ROGUE SMUGGLING TRAFFIC SMOKE] FAIL live TrafficManager carrier proof: {liveReason}");
                (int passed, int failed) = new Phase68RogueSmugglingTrafficSmokeTest().Run();
                int totalPassed = passed + (liveSuccess ? 1 : 0);
                int totalFailed = failed + (liveSuccess ? 0 : 1);
                Console.WriteLine($"[PHASE 68 ROGUE SMUGGLING TRAFFIC SMOKE] TOTAL: {totalPassed} passed, {totalFailed} failed");
                return (totalPassed, totalFailed);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 68 ROGUE SMUGGLING TRAFFIC SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase69SmokeTest()
        {
            try
            {
                (bool liveSuccess, string liveReason) = RunLivePhase69ProductionProof();
                Console.WriteLine(liveSuccess
                    ? "[PHASE 69 LAWFUL CONTRABAND INTERDICTION SMOKE] PASS live TrafficManager detected and destroyed a real Phase 68 carrier"
                    : $"[PHASE 69 LAWFUL CONTRABAND INTERDICTION SMOKE] FAIL live production proof: {liveReason}");
                (int passed, int failed) = new Phase69LawfulContrabandInterdictionSmokeTest(GraphicsDevice).Run();
                int totalPassed = passed + (liveSuccess ? 1 : 0);
                int totalFailed = failed + (liveSuccess ? 0 : 1);
                Console.WriteLine($"[PHASE 69 LAWFUL CONTRABAND INTERDICTION SMOKE] TOTAL: {totalPassed} passed, {totalFailed} failed");
                return (totalPassed, totalFailed);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 69 LAWFUL CONTRABAND INTERDICTION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase70SmokeTest()
        {
            try
            {
                return new Phase70PlayerContrabandInterdictionSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 70 PLAYER CONTRABAND INTERDICTION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase71SmokeTest()
        {
            try
            {
                return new Phase71LawfulContrabandStopAndComplianceSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 71 LAWFUL CONTRABAND STOP AND COMPLIANCE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase72SmokeTest()
        {
            try
            {
                return new Phase72LawfulContrabandStopUxPersistenceSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 72 LAWFUL CONTRABAND STOP UX PERSISTENCE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase73SmokeTest()
        {
            try
            {
                return new Phase73PlayerSmugglingContractsSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 73 PLAYER SMUGGLING CONTRACTS SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase74SmokeTest()
        {
            try
            {
                return new Phase74RepeatSmugglerEscalationSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 74 REPEAT-SMUGGLER ESCALATION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase75SmokeTest()
        {
            try
            {
                return new Phase75LawEnforcementReputationReadabilitySmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 75 LAW-ENFORCEMENT REPUTATION READABILITY SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase76SmokeTest()
        {
            try
            {
                return new Phase76PoliceAttentionTransitionNotificationsSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 76 POLICE ATTENTION TRANSITION NOTIFICATIONS SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase77SmokeTest()
        {
            try
            {
                return new Phase77FugitiveDockingRestrictionsSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 77 FUGITIVE DOCKING RESTRICTIONS SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase78SmokeTest()
        {
            try
            {
                return new Phase78LawfulFugitiveSurrenderSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 78 LAWFUL FUGITIVE SURRENDER SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase79SmokeTest()
        {
            try
            {
                return new Phase79SurrenderFireCessationSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 79 SURRENDER FIRE CESSATION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase80SmokeTest()
        {
            try
            {
                return new Phase80SurrenderFlightStateNormalizationSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 80 SURRENDER FLIGHT-STATE NORMALIZATION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase81SmokeTest()
        {
            try
            {
                return new Phase81NpcPirateCargoDemandSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 81 NPC PIRATE CARGO DEMAND SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase82SmokeTest()
        {
            try
            {
                return new Phase82PirateHaulRecoverySmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 82 PIRATE HAUL RECOVERY AND PROVENANCE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase83SmokeTest()
        {
            try
            {
                return new Phase83PirateDemandHailSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 83 PIRATE DEMAND HAIL SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase84SmokeTest()
        {
            try
            {
                return new Phase84PirateHailInputResponseSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 84 PIRATE HAIL INPUT AND RESPONSE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase85SmokeTest()
        {
            try
            {
                return new Phase85PirateDemandPresentationCleanupSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 85 PIRATE DEMAND PRESENTATION CLEANUP SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase86SmokeTest()
        {
            try
            {
                return new Phase86SpaceflightEncounterHudStateCleanupSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 86 SPACEFLIGHT ENCOUNTER HUD STATE CLEANUP SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase87SmokeTest()
        {
            try
            {
                return new Phase87DiscoverableDerelictSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 87 DISCOVERABLE DERELICT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase88SmokeTest()
        {
            try
            {
                return new Phase88MultiSystemDerelictSmokeTest(GraphicsDevice).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PHASE 88 MULTI-SYSTEM DERELICT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        /// <summary>
        /// Uses a live configured Rogue smuggling route and the production
        /// TrafficManager/loot callbacks. The focused class below supplies
        /// deterministic local coverage for the full pod race and save/reset
        /// matrix.
        /// </summary>
        private (bool Success, string FailureReason) RunLivePhase69ProductionProof()
        {
            TrafficZoneConfig route = _trafficManager?.ConfiguredRogueSmugglingRoutes?.FirstOrDefault();
            if (_trafficManager == null || _rogueSmuggling == null || route == null ||
                !route.RouteStart.HasValue || !route.RouteEnd.HasValue)
            {
                return (false, "live traffic, smuggling manager, or configured Rogue route was unavailable");
            }

            // The aggregate smoke runner executes Phase 68 immediately before
            // this proof. Reload the current production traffic zones so the
            // route's deterministic spawn direction/serial and active-zone
            // membership do not inherit the prior proof's lifecycle state.
            string routeId = route.Id;
            _trafficManager.LoadZonesForSystem(_currentSystemIndex, Console.WriteLine);
            route = _trafficManager.ConfiguredRogueSmugglingRoutes.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, routeId, StringComparison.OrdinalIgnoreCase));
            if (route == null || !route.RouteStart.HasValue || !route.RouteEnd.HasValue)
                return (false, "live Rogue route was unavailable after production traffic reset");

            _trafficManager.Update(
                new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(RogueSmugglingManager.SpawnIntervalSeconds + 1f)),
                _playerShip,
                _reputationManager,
                Console.WriteLine);
            RogueSmugglingShipment shipment = _rogueSmuggling.ActiveShipments.FirstOrDefault();
            if (shipment?.Carrier == null || shipment.RemainingQuantity <= 0)
            {
                Station origin = _stationManager?.GetStations()?.FirstOrDefault(station =>
                    string.Equals(_commodityDealer.MarketManager.GetStationId(station), route.OriginStationId, StringComparison.OrdinalIgnoreCase));
                string stock = string.Join(",", (_commodityDealer.MarketManager.GetBlackMarketListingsForStation(origin) ?? new List<StationMarketListing>())
                    .Where(listing => listing?.Commodity?.IsContraband == true)
                    .Select(listing => $"{listing.Commodity.Id}:{listing.Stock}"));
                return (false, $"TrafficManager did not create a real manifest-bearing carrier (active={_rogueSmuggling.ActiveShipmentCount}, zone={_trafficManager.GetActiveShipCount(route.Id)}, npc={_npcShips.Count}, stock={stock})");
            }

            NpcShip police = new(
                "Phase 69 Live Liberty Police",
                shipment.Carrier.Position,
                shipment.Carrier.Position,
                1f,
                0f,
                FactionManager.LibertyPolice);
            police.ConfigureTrafficBehavior(
                TrafficZoneBehaviorType.LawfulPatrol,
                "phase69-live-police",
                police.Position,
                800f,
                180f,
                ContrabandEnforcementPolicy.DefaultDetectionRange);
            police.SetLoadout(NpcEquipmentLoadoutFactory.CreateForNpc(
                "Smoke Fighter",
                FactionManager.LibertyPolice,
                "SMOKE/fighter",
                TrafficZoneBehaviorType.LawfulPatrol,
                NpcLoadoutTier.Standard));
            _npcShips.Add(police);
            _spaceObjects.Add(police);
            _trafficManager.Update(
                new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.1f)),
                new Ship(new Vector3(1_000_000f, 0f, 0f)),
                _reputationManager,
                Console.WriteLine);

            bool detected = police.FactionCombatTarget == shipment.Carrier &&
                police.FactionCombatTargetOrigin == FactionCombatTargetOrigin.ContrabandEnforcement;
            if (!detected)
                return (false, "live police target was not acquired from the actual contraband manifest");

            int initialQuantity = shipment.RemainingQuantity;
            shipment.Carrier.ApplyCombatDamage(
                shipment.Carrier.Shields.CurrentShields + shipment.Carrier.Hull.MaxHull + 10f,
                NpcDestructionSource.Npc);
            bool destroyed = shipment.Carrier.IsDestroyed;
            int physicalContraband = _lootManager?.ActivePods
                .Where(pod => pod?.GetCommodity()?.IsContraband == true)
                .Sum(pod => pod.Quantity) ?? 0;
            bool lost = _rogueSmuggling.TryGetSettlementByIdentity(
                shipment.ShipmentIdentity,
                out RogueSmugglingShipmentSettlement settlement) &&
                settlement == RogueSmugglingShipmentSettlement.Lost;

            return destroyed && lost && physicalContraband == initialQuantity
                ? (true, string.Empty)
                : (false, $"destroyed={destroyed}, settlement={settlement}, physical={physicalContraband}/{initialQuantity}");
        }

        private (bool Success, string FailureReason) RunLivePhase68ProductionProof()
        {
            RogueSmugglingShipment shipment = null;
            TrafficZoneConfig route = _trafficManager?.ConfiguredRogueSmugglingRoutes?.FirstOrDefault();
            if (_trafficManager == null || _rogueSmuggling == null || route == null ||
                !route.RouteStart.HasValue || !route.RouteEnd.HasValue || _stationManager?.GetStations() == null)
                return (false, "live traffic, smuggling manager, route, or stations were unavailable");

            _trafficManager.Update(
                new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(RogueSmugglingManager.SpawnIntervalSeconds + 1f)),
                _playerShip,
                _reputationManager,
                Console.WriteLine);
            shipment = _rogueSmuggling.ActiveShipments.FirstOrDefault();
            if (shipment?.Carrier == null)
                return (false, "TrafficManager did not spawn a live Rogue smuggler");

            Station destination = _stationManager.GetStations().FirstOrDefault(station =>
                string.Equals(_commodityDealer.MarketManager.GetStationId(station), shipment.DestinationStationId, StringComparison.OrdinalIgnoreCase));
            if (destination == null)
                return (false, "live shipment destination station was unavailable");

            Dictionary<string, int> destinationBefore = shipment.Manifest.Stacks.ToDictionary(
                stack => stack.Commodity.Id,
                stack => _commodityDealer.MarketManager.GetListingForCommodity(
                    destination,
                    stack.Commodity,
                    MarketSurface.BlackMarket)?.Stock ?? -1,
                StringComparer.OrdinalIgnoreCase);

            Vector3 destinationPosition = shipment.DestinationIsRouteEnd
                ? route.RouteEnd.Value
                : route.RouteStart.Value;
            shipment.Carrier.Position = destinationPosition + new Vector3(90f, 0f, 0f);
            // The normal interaction pass may have selected this carrier for
            // a nearby ambient pirate. Clear only that pre-existing smoke-test
            // encounter so the proof exercises the physical arrival path.
            shipment.Carrier.ClearEncounterState();
            shipment.Carrier.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1)), null, _playerShip, _reputationManager);

            bool delivered = _rogueSmuggling.TryGetSettlementByIdentity(
                shipment.ShipmentIdentity,
                out RogueSmugglingShipmentSettlement settlement) &&
                settlement == RogueSmugglingShipmentSettlement.Delivered;
            bool exact = delivered && shipment.Manifest.Stacks.All(stack =>
                (_commodityDealer.MarketManager.GetListingForCommodity(
                    destination,
                    stack.Commodity,
                    MarketSurface.BlackMarket)?.Stock ?? -1) ==
                destinationBefore[stack.Commodity.Id] + stack.InitialQuantity);
            if (settlement == RogueSmugglingShipmentSettlement.Delivered)
                RestoreLivePhase68MarketState(shipment);
            return exact
                ? (true, string.Empty)
                : (false, $"settled={settlement}, destination stock did not match the live manifest");
        }

        private void RestoreLivePhase68MarketState(RogueSmugglingShipment shipment)
        {
            if (shipment?.Manifest?.Stacks == null || _stationManager?.GetStations() == null)
                return;

            Station origin = _stationManager.GetStations().FirstOrDefault(station =>
                string.Equals(_commodityDealer.MarketManager.GetStationId(station), shipment.OriginStationId, StringComparison.OrdinalIgnoreCase));
            Station destination = _stationManager.GetStations().FirstOrDefault(station =>
                string.Equals(_commodityDealer.MarketManager.GetStationId(station), shipment.DestinationStationId, StringComparison.OrdinalIgnoreCase));
            if (origin == null || destination == null ||
                string.Equals(shipment.OriginStationId, shipment.DestinationStationId, StringComparison.OrdinalIgnoreCase))
                return;

            foreach (TraderCargoStack stack in shipment.Manifest.Stacks.Where(candidate =>
                candidate?.Commodity?.IsContraband == true && candidate.InitialQuantity > 0))
            {
                _commodityDealer.MarketManager.TryAddCriminalSupply(
                    origin,
                    stack.Commodity,
                    stack.InitialQuantity,
                    out _,
                    out _);
                _commodityDealer.MarketManager.TryRemoveCriminalSupply(
                    destination,
                    stack.Commodity,
                    stack.InitialQuantity,
                    0,
                    out _);
            }
        }

        private (int Passed, int Failed) RunFactionDistressResponseSmokeTest()
        {
            try
            {
                return new FactionDistressResponseSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION DISTRESS RESPONSE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionCombatEscalationSmokeTest()
        {
            try
            {
                return new FactionCombatEscalationSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION COMBAT ESCALATION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionCombatDisengagementSmokeTest()
        {
            try
            {
                return new FactionCombatDisengagementSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION COMBAT DISENGAGEMENT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionCombatCommunicationSmokeTest()
        {
            try
            {
                return new FactionCombatCommunicationSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION COMBAT COMMUNICATION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFactionBountyRewardSmokeTest()
        {
            try
            {
                return new FactionBountyRewardSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FACTION BOUNTY REWARD SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunContrabandSmokeTest()
        {
            try
            {
                var harness = new ContrabandSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CONTRABAND SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunBlackMarketSmokeTest()
        {
            try
            {
                return new BlackMarketSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[BLACK MARKET SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPhase57SmokeTest()
        {
            return new Phase57StolenCargoSmokeTest().Run();
        }

        private (int Passed, int Failed) RunPoliceEnforcementSmokeTest()
        {
            try
            {
                return new PoliceEnforcementSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[POLICE ENFORCEMENT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunPoliceFugitiveSmokeTest()
        {
            try
            {
                return new PoliceFugitiveSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[POLICE FUGITIVE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunTrafficSmokeTest()
        {
            try
            {
                var harness = new TrafficSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TRAFFIC SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunLootSmokeTest()
        {
            try
            {
                var harness = new LootSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LOOT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunCombatSalvageSmokeTest()
        {
            try
            {
                return new CombatSalvageSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[COMBAT SALVAGE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunEquipmentSalvageSmokeTest()
        {
            try
            {
                return new EquipmentSalvageSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[EQUIPMENT SALVAGE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunMissionSmokeTest()
        {
            try
            {
                var harness = new MissionSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MISSION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunFreightSmokeTest()
        {
            return new FreightContractSmokeTest().Run();
        }

        private (int Passed, int Failed) RunPhase60SmokeTest()
        {
            return new Phase60ShortageSupplySmokeTest().Run();
        }

        private (int Passed, int Failed) RunPhase61SmokeTest()
        {
            return new Phase61MarketConsumptionSmokeTest().Run();
        }

        private (int Passed, int Failed) RunExportSmokeTest()
        {
            return new ExportContractSmokeTest().Run();
        }

        private void StartPerformanceMission()
        {
            if (_missionManager?.ActiveMission != null || _missionWorldManager == null)
            {
                return;
            }

            Station origin = _stationManager?.GetStations()?.FirstOrDefault();
            Mission mission = Mission.FromDefinition(
                MissionCatalog.GetById(MissionCatalog.RogueHuntId),
                "Performance Diagnostics",
                origin?.FactionId);
            if (_missionManager.AcceptMission(mission, origin))
            {
                Console.WriteLine(
                    $"[PERF] Active mission started: {mission.Title} {mission.CurrentProgress}/{mission.RequiredProgress}");
            }
            else
            {
                Console.WriteLine("[PERF] Could not start mission-active performance scenario");
            }
        }

        private (int Passed, int Failed) RunNavSmokeTest()
        {
            try
            {
                var harness = new NavSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[NAV SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunDockSmokeTest()
        {
            try
            {
                var harness = new DockSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DOCK SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunShipSmokeTest()
        {
            try
            {
                var harness = new ShipDealerSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SHIP SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunEquipmentSmokeTest()
        {
            try
            {
                var harness = new EquipmentDealerSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[EQUIPMENT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunHardpointSmokeTest()
        {
            try
            {
                var harness = new HardpointSmokeTest();
                return harness.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[HARDPOINT SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunBarSocialSmokeTest()
        {
            return new StationBarSocialSmokeTest().Run();
        }

        private (int Passed, int Failed) RunMarketIntelligenceSmokeTest()
        {
            try
            {
                return new MarketIntelligenceSmokeTest(_stationManager?.GetStations()).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MARKET INTELLIGENCE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunTradePlanSmokeTest()
        {
            try
            {
                return new TradePlanSmokeTest(_stationManager?.GetStations()).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TRADE PLAN SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunTradeUxSmokeTest()
        {
            return new TradeUxSmokeTest().Run();
        }

        private (int Passed, int Failed) RunCrossSystemTradeRouteSmokeTest()
        {
            try
            {
                return new CrossSystemTradeRouteSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CROSS-SYSTEM TRADE ROUTE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunProductionMultiSystemTradeRouteSmokeTest()
        {
            try
            {
                return new ProductionMultiSystemTradeRouteSmokeTest(_config).Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PRODUCTION ROUTE SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunTradeRouteValidationSmokeTest()
        {
            try
            {
                return new TradeRouteValidationBootstrapSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TRADE ROUTE VALIDATION SMOKE] FAILED TO RUN: {ex.Message}");
                return (0, 1);
            }
        }

        private bool HandleSaveLoadHotkeys(KeyboardState keyboardState)
        {
            if (keyboardState.IsKeyDown(Keys.F6) && _prevKeys.IsKeyUp(Keys.F6))
            {
                TryQuickSave();
            }

            if (keyboardState.IsKeyDown(Keys.F8) && _prevKeys.IsKeyUp(Keys.F8))
            {
                if (TryQuickLoad())
                {
                    return true;
                }
            }

            return false;
        }

        private void TryAutoLoadSavedGame()
        {
            if (_saveGameManager == null || !_saveGameManager.HasSaveFile())
            {
                return;
            }

            TryQuickLoad(showMissingSaveFailure: false);
        }

        private bool TryQuickSave()
        {
            if (_saveGameManager == null)
            {
                _notificationManager?.ShowMessage("Save Failed", 2f);
                return false;
            }

            SaveGameData saveData = CaptureSaveData();
            if (_saveGameManager.TrySave(saveData, out string failureReason))
            {
                _notificationManager?.ShowMessage("Game Saved", 2f);
                return true;
            }

            _notificationManager?.ShowMessage("Save Failed", 2f);
            return false;
        }

        private bool TryQuickLoad(bool showMissingSaveFailure = true)
        {
            if (_saveGameManager == null)
            {
                if (showMissingSaveFailure)
                {
                    _notificationManager?.ShowMessage("Load Failed", 2f);
                }
                return false;
            }

            if (!_saveGameManager.TryLoad(out SaveGameData saveData, out string failureReason))
            {
                if (showMissingSaveFailure || !string.Equals(failureReason, "save file not found", StringComparison.OrdinalIgnoreCase))
                {
                    _notificationManager?.ShowMessage("Load Failed", 2f);
                }
                return false;
            }

            if (!ApplySaveData(saveData, out string applyFailureReason))
            {
                _notificationManager?.ShowMessage("Load Failed", 2f);
                Console.WriteLine($"[SAVE] Load failed: {applyFailureReason}");
                return false;
            }

            _notificationManager?.ShowMessage("Game Loaded", 2f);
            IsMouseVisible = !_playerShip.IsFreeFlightMode;
            _inputCooldown = InputCooldownTime;
            return true;
        }

        private SaveGameData CaptureSaveData()
        {
            var saveData = new SaveGameData
            {
                PlayerCredits = _playerCredits?.Credits ?? 0,
                CurrentSystemIndex = _currentSystemIndex,
                CurrentShipName = _shipDealer?.CurrentPlayerShip?.Name ?? "Scimitar",
                PlayerPosition = SaveVector3Data.From(_playerShip?.Position ?? Vector3.Zero),
                PlayerVelocity = SaveVector3Data.From(_playerShip?.Velocity ?? Vector3.Zero),
                PlayerForward = SaveVector3Data.From(_playerShip?.Forward ?? Vector3.Forward)
            };

            (int Nanobots, int ShieldBatteries) consumables = _saveGameManager?.CaptureConsumables(_playerShip?.Loadout)
                ?? (0, 0);
            saveData.Nanobots = consumables.Nanobots;
            saveData.ShieldBatteries = consumables.ShieldBatteries;

            saveData.OwnedEquipment = _saveGameManager?.CaptureOwnedEquipment(_playerShip?.Loadout) ?? new List<SaveOwnedEquipmentData>();
            saveData.MountedEquipment = _saveGameManager?.CaptureMountedEquipment(_playerShip?.Loadout) ?? new List<SaveMountedEquipmentData>();
            saveData.Cargo = _saveGameManager?.CaptureCargo(_playerShip?.CargoHold) ?? new List<SaveCargoItemData>();
            saveData.FactionReputation = _saveGameManager?.CaptureReputation(_reputationManager) ?? new List<SaveFactionReputationData>();
            saveData.TemporaryHostility = _saveGameManager?.CaptureTemporaryHostility(_reputationManager) ?? new List<SaveTemporaryHostilityData>();
            saveData.ActiveMissions = _saveGameManager?.CaptureMissions(_missionManager?.ActiveMissions) ?? new List<SaveMissionData>();
            saveData.CompletedMissions = _saveGameManager?.CaptureMissions(_missionManager?.CompletedMissions) ?? new List<SaveMissionData>();
            saveData.PhysicalMissionCargoPods = _lootManager?.CaptureMissionCargoPods() ?? new List<SaveCargoPodData>();
            saveData.PhysicalCargoPods = _lootManager?.CaptureCargoPods() ?? new List<SaveCargoPodData>();
            saveData.StationMarkets = _commodityDealer?.CaptureMarketState() ?? new List<SaveMarketStateData>();
            saveData.EconomicShipments = _economicShipments?.CaptureState() ?? new List<SaveEconomicShipmentData>();
            saveData.RogueSmugglingShipments = _rogueSmuggling?.CaptureState() ?? new List<SaveRogueSmugglingShipmentData>();
            saveData.AmbientPirateRaids = _trafficManager?.CaptureAmbientPirateRaids() ?? new List<SaveAmbientPirateRaidData>();
            saveData.TradeRouteRisks = _tradeRouteRisk?.CaptureState()?.ToList() ?? new List<SaveTradeRouteRiskData>();
            saveData.MarketElapsedMilliseconds = _commodityDealer?.MarketManager?.ElapsedMilliseconds ?? 0L;
            saveData.MarketIntelligence = _marketIntelligence?.CaptureState() ?? new List<SaveMarketIntelligenceData>();
            saveData.TradePlan = _tradePlanManager?.CaptureState();
            saveData.DerelictRecoveredSiteIds = _derelictRecovery?.CaptureState() ?? new List<string>();

            return saveData;
        }

        private bool ApplySaveData(SaveGameData saveData, out string failureReason)
        {
            failureReason = string.Empty;

            if (saveData == null)
            {
                failureReason = "save data was null";
                return false;
            }

            _economicShipments?.PrepareForSaveLoadRebind(saveData.EconomicShipments);
            _rogueSmuggling?.PrepareForSaveLoadRebind(saveData.RogueSmugglingShipments);

            int targetSystemIndex = Math.Max(1, saveData.CurrentSystemIndex);
            _playerTargetScan?.Reset();
            _piracyDemand?.Reset();
            _npcPirateCargoDemand?.Reset();
            _pirateDemandHail?.ClearTransientState();
            _policeScanSystem?.Reset();
            _policeContrabandStopCoordinator?.Reset();
            _policeFugitiveManager?.Reset(Console.WriteLine, "save/load");
            if (_stationDockUI?.IsDocked == true)
            {
                _stationDockUI.Undock();
            }

            ClearTradePlanNavigation();

            // Trade-lane transit and transient disruption are intentionally
            // runtime-only. A load always starts ordinary free flight.
            _tradelaneManager?.ResetTransientState();

            HandleSystemChange(targetSystemIndex, null);

            ShipDefinition shipDefinition = _shipDealer?.GetShipByName(saveData.CurrentShipName) ?? _shipDealer?.CurrentPlayerShip;
            if (shipDefinition == null)
            {
                failureReason = "no ship definition was available";
                return false;
            }

            _shipDealer?.SetCurrentShip(shipDefinition);
            shipDefinition.ApplyToShip(_playerShip);

            List<string> loadoutWarnings = new();
            ShipLoadout loadout = ShipLoadout.CreateStarterLoadout(false);
            if (_saveGameManager != null)
            {
                loadout = _saveGameManager.BuildLoadout(saveData, shipDefinition, out loadoutWarnings);
            }
            _playerShip.SetLoadout(loadout);

            _playerCredits?.SetCredits(saveData.PlayerCredits);
            _saveGameManager?.ApplyReputation(_reputationManager, saveData);
            _saveGameManager?.ApplyTemporaryHostility(_reputationManager, saveData);
            _commodityDealer?.MarketManager?.RestoreElapsedMilliseconds(saveData.MarketElapsedMilliseconds);
            _commodityDealer?.RestoreMarketState(saveData.StationMarkets);
            _tradeRouteRisk?.RestoreState(saveData.TradeRouteRisks);
            _economicShipments?.CompleteRebind();
            _rogueSmuggling?.CompleteRebind();
            _marketIntelligence?.Clear();
            _marketIntelligence?.RestoreState(saveData.MarketIntelligence);

            if (_saveGameManager != null)
            {
                List<string> cargoWarnings = new();
                List<string> missionWarnings = new();
                _saveGameManager.ApplyCargo(_playerShip.CargoHold, saveData, out cargoWarnings);
                _saveGameManager.ApplyMissions(_missionManager, saveData, out missionWarnings);

                foreach (string warning in loadoutWarnings)
                {
                    Console.WriteLine($"[SAVE] Loadout: {warning}");
                }

                foreach (string warning in cargoWarnings)
                {
                    Console.WriteLine($"[SAVE] Cargo: {warning}");
                }

                foreach (string warning in missionWarnings)
                {
                    Console.WriteLine($"[SAVE] Mission: {warning}");
                }
            }

            _tradePlanManager?.RestoreState(saveData.TradePlan);

            // Phase 87: durable derelict recovery restores before the world
            // objects are refreshed so the rebuilt sites reflect it. Legacy
            // saves carry no field (null) and restore as fully unrecovered.
            _derelictRecovery?.RestoreState(saveData.DerelictRecoveredSiteIds);
            RefreshDerelictWrecksForSystem(targetSystemIndex);

            _playerShip.ApplySavedState(
                saveData.PlayerPosition.ToVector3(_playerShip.Position),
                saveData.PlayerVelocity.ToVector3(Vector3.Zero),
                saveData.PlayerForward.ToVector3(_playerShip.Forward));

            _missionWorldManager?.RebindActiveMissions(_missionManager?.ActiveMissions ?? Array.Empty<Mission>());
            IEnumerable<SaveCargoPodData> savedPods = saveData.PhysicalCargoPods != null && saveData.PhysicalCargoPods.Count > 0
                ? saveData.PhysicalCargoPods
                : saveData.PhysicalMissionCargoPods;
            _lootManager?.RestoreCargoPods(
                savedPods,
                missionId => _missionManager?.ActiveMissions?.Any(mission => mission?.Id == missionId) == true);
            _trafficManager?.RestoreAmbientPirateRaids(saveData.AmbientPirateRaids, Console.WriteLine);

            _playerShip.SetNotificationManager(_notificationManager);
            _playerShip.SetExplosionSystem(_explosionParticles);
            _playerShip.SetDamageSmokeSystem(_damageSmokeParticles);

            if (_weaponSystem != null)
            {
                _weaponSystem.SetWeaponEnergySystem(_playerShip.WeaponEnergy);
            }

            _gotoAutopilot?.Initialize(
                _playerShip,
                _tradelaneManager,
                _jumpHoleManager,
                _stationManager?.GetStations() ?? new List<Station>(),
                _spaceObjects,
                _npcShips,
                _notificationManager,
                GraphicsDevice,
                _font,
                _reputationManager);

            SyncMountedGunWeaponProfile();
            MarkFirstDockHintCompleted();

            _currentSystemIndex = targetSystemIndex;
            PlotTradePlanNavigation(showNotification: false);
            failureReason = string.Empty;
            return true;
        }

        protected override void Update(GameTime gameTime)
        {
            _performanceDiagnostics.BeginUpdate(gameTime, _stationTestMode);
            try
            {
                UpdateCore(gameTime);
            }
            finally
            {
                _performanceDiagnostics.EndUpdate(_stationTestMode);
                if (_performanceDiagnostics.ShouldStop(gameTime.TotalGameTime.TotalSeconds))
                {
                    _performanceDiagnostics.PrintSummary();
                    Exit();
                }
            }
        }

        private void UpdateCore(GameTime gameTime) {
            KeyboardState keyboardState = Keyboard.GetState();
            MouseState mouseState = Mouse.GetState();
            float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
            _simulationTimestampSeconds = gameTime.TotalGameTime.TotalSeconds;

            // Market recovery is driven by elapsed simulation time, not update
            // call count. The dealer advances even while the station terminal
            // is closed, and applies work lazily only to accessed markets.
            _commodityDealer?.AdvanceTime(gameTime.ElapsedGameTime.TotalSeconds);
            ApplyLaneReview(deltaTime);

            if (_performanceAutoStation && !_stationTestMode && gameTime.TotalGameTime.TotalSeconds >= 2.0)
            {
                EnterStationTestMode(keyboardState);
            }

            // Handle input cooldown after window activation
            if (_inputCooldown > 0) {
                _inputCooldown -= deltaTime;
                _prevKeys = keyboardState;
                _prevMouseState = mouseState;
                return; // Skip the rest of the update logic
            }

            // Station interior path. The authoritative ship, flight camera, and
            // space simulation are paused for both developer and real docked
            // sessions; the explicit session controls the exit behavior.
            if (_stationTestMode) {
                UpdateStationTestMode(gameTime, keyboardState, mouseState);
                _prevKeys = keyboardState;
                _prevMouseState = mouseState;
                base.Update(gameTime);
                return;
            }

            // F10 remains a developer-only shortcut into the generic station
            // bay. A real docked session is entered only by docking completion.
            if (keyboardState.IsKeyDown(Keys.F10) && _prevKeys.IsKeyUp(Keys.F10)) {
                EnterStationTestMode(keyboardState);
                _prevKeys = keyboardState;
                _prevMouseState = mouseState;
                base.Update(gameTime);
                return;
            }

            if (HandleSaveLoadHotkeys(keyboardState))
            {
                _prevKeys = keyboardState;
                _prevMouseState = mouseState;
                base.Update(gameTime);
                return;
            }

            // Toggle system map with M
            if (keyboardState.IsKeyDown(Keys.M) && _prevKeys.IsKeyUp(Keys.M)) {
                if (_stationDockUI?.IsDocked != true && _jumpHoleManager?.IsInTransit != true) {
                    _systemMap?.Toggle();
                    Console.WriteLine($"[MAP] System map {(_systemMap?.IsVisible == true ? "OPENED" : "CLOSED")}");
                }
            }

            // Update system map data and animation
            if (_systemMap != null) {
                string sysName = _config.GetSystem(_currentSystemIndex)?.Description ?? $"System {_currentSystemIndex}";
                List<SpaceObject> missionHighlights = _missionWaypointSystem?.GuidanceData.Values
                    .Where(data => data?.Mission?.Status == MissionStatus.Active && data.TargetObject != null)
                    .SelectMany(data => new[] { data.TargetObject, data.DestinationObject })
                    .Where(obj => obj != null)
                    .Distinct()
                    .ToList() ?? new List<SpaceObject>();
                _systemMap.UpdateData(_spaceObjects, _jumpHoleManager?.GetJumpHoles(), _tradelaneManager?.GetTradeLanes(), _playerShip.Position, sysName, missionHighlights);
                _systemMap.Update(gameTime);
            }

            // If system map is open, handle map click targeting then consume input
            if (_systemMap?.IsVisible == true) {
                IsMouseVisible = true; // Always show cursor on the map
                // Left-click on map icon selects that object as the player's target
                if (mouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released) {
                    var clickPos = new Vector2(mouseState.X, mouseState.Y);
                    var clicked = _systemMap.HandleClick(clickPos, _spaceObjects);
                    if (clicked != null) {
                        SelectSpaceObjectTarget(clicked, "Map click");
                    }
                }
                // ESC closes the map
                if (keyboardState.IsKeyDown(Keys.Escape) && _prevKeys.IsKeyUp(Keys.Escape)) {
                    _systemMap.Hide();
                }
                _prevKeys = keyboardState;
                _prevMouseState = mouseState;
                base.Update(gameTime);
                return;
            }

            // If docked, handle station UI input
            if (_stationDockUI?.IsDocked == true) {
                _playerTargetScan?.Reset();
                HandleDockedInput(keyboardState);
                _prevKeys = keyboardState;
                return; // Don't update ship while docked
            }

            // Temporary hostility advances only with gameplay simulation time.
            // Station interiors intentionally pause flight simulation.
            _reputationManager?.UpdateTemporaryHostility(deltaTime);

            // Skip normal update if in jump transit
            if (_jumpHoleManager?.IsInTransit == true) {
                _playerTargetScan?.Reset();
                _jumpHoleManager.Update(gameTime, _playerShip.Position, keyboardState);
                _policeScanSystem?.Update(
                    gameTime,
                    _playerShip,
                    _npcShips,
                    _playerCredits,
                    _reputationManager,
                    playerDocked: false,
                    playerInTradeLaneTransit: true,
                    _notificationManager,
                    Console.WriteLine);
                _policeFugitiveManager?.Update(
                    deltaTime,
                    _playerShip,
                    _npcShips,
                    Console.WriteLine);
                _policeContrabandStopCoordinator?.Update(
                    _playerShip,
                    _npcShips,
                    _trafficManager,
                    _policeScanSystem,
                    _policeFugitiveManager,
                    _reputationManager,
                    Console.WriteLine);
                _prevKeys = keyboardState;
                _prevMouseState = mouseState;
                base.Update(gameTime);
                return;
            }

            // Update tradelane manager (handles transit lock)
            _tradelaneManager?.Update(gameTime, _playerShip, _npcShips, keyboardState);
            if (_weaponSystem != null)
            {
                _weaponSystem.SetFireAuthorization(
                    _playerShip?.IsTradeLaneTransit != true &&
                    _playerShip?.CruiseDrive.BlocksStandardWeapons != true);
            }

            // Keep autopilot obstacle list up-to-date
            _gotoAutopilot?.Initialize(
                _playerShip,
                _tradelaneManager,
                _jumpHoleManager,
                _stationManager?.GetStations() ?? new System.Collections.Generic.List<Station>(),
                _spaceObjects,
                _npcShips,
                _notificationManager,
                GraphicsDevice,
                _font,
                _reputationManager);

            // If in tradelane transit, skip normal ship input but still update visuals
            if (_tradelaneManager?.IsInTransit == true) {
                UpdatePlayerTargetScan(deltaTime, forcedTradeLaneTransit: true);
                _policeScanSystem?.Update(
                    gameTime,
                    _playerShip,
                    _npcShips,
                    _playerCredits,
                    _reputationManager,
                    playerDocked: false,
                    playerInTradeLaneTransit: true,
                    _notificationManager,
                    Console.WriteLine);
                _policeFugitiveManager?.Update(
                    deltaTime,
                    _playerShip,
                    _npcShips,
                    Console.WriteLine);
                _policeContrabandStopCoordinator?.Update(
                    _playerShip,
                    _npcShips,
                    _trafficManager,
                    _policeScanSystem,
                    _policeFugitiveManager,
                    _reputationManager,
                    Console.WriteLine);
                _camera.Follow(_playerShip.Position, _playerShip.Forward, _playerShip.Up, 0.3f);
                _prevKeys = keyboardState;
                _prevMouseState = mouseState;
                base.Update(gameTime);
                return;
            }

            // Update jump hole manager
            _jumpHoleManager?.Update(gameTime, _playerShip.Position, keyboardState);

            // Update nearest station for docking
            _playerShip.UpdateNearestStation(_stationManager.GetStations());

            // Check for docking request (F3)
            if (keyboardState.IsKeyDown(Keys.F3) && _prevKeys.IsKeyUp(Keys.F3)) {
                Station dockTarget = ResolveDockAssistTarget();
                if (dockTarget == null) {
                    _notificationManager?.ShowMessage("No dockable station found", 2f);
                    Console.WriteLine("[DOCK ASSIST] No dockable station resolved");
                }
                else if (!TryStartDockAssist(dockTarget, useNearestLabel: !ReferenceEquals(GetSelectedStationTarget(), dockTarget))) {
                    string dockDeniedReason = string.IsNullOrWhiteSpace(_stationDockUI?.LastDockingDeniedReason)
                        ? _gotoAutopilot?.LastDockingDeniedReason
                        : _stationDockUI.LastDockingDeniedReason;
                    _notificationManager?.ShowMessage(
                        string.IsNullOrWhiteSpace(dockDeniedReason)
                            ? "Docking denied by station security"
                            : dockDeniedReason,
                        3f);
                }
            }

            // Network connection toggle with F9
            if (keyboardState.IsKeyDown(Keys.F9) && _prevKeys.IsKeyUp(Keys.F9)) {
                if (_networkManager == null) {
                    _gameSettings.EnableOnlineMode = true;
                    InitializeNetworkManager();
                    _notificationManager?.ShowMessage("Online Mode Enabled", 2f);
                } else if (_networkManager.IsConnected) {
                    _ = _networkManager.DisconnectAsync();
                    _notificationManager?.ShowMessage("Disconnected", 2f);
                } else {
                    _ = _networkManager.ConnectAsync(_gameSettings.PlayerName, _gameSettings.ServerUrl);
                    _notificationManager?.ShowMessage("Connecting...", 2f);
                }
            }

            // Network update
            if (_networkManager?.IsConnected == true) {
                _networkUpdateTimer += deltaTime;
                float updateInterval = 1f / _gameSettings.NetworkUpdateRate;

                if (_networkUpdateTimer >= updateInterval) {
                    _ = _networkManager.SendPlayerStateAsync(_playerShip);
                    _networkUpdateTimer = 0f;
                }
            }

            // Initialize last position on first frame
            if (_firstFrame) {
                _lastPlayerPosition = _playerShip.Position;
                _firstFrame = false;
            }

            // Debug output every second with distance traveled
            _debugTimer += deltaTime;
            if (_debugTimer >= 1f) {
                _debugTimer = 0f;
                float distanceTraveled = Vector3.Distance(_playerShip.Position, _lastPlayerPosition);
                Console.WriteLine($"=========== MOVEMENT DEBUG ===========");
                Console.WriteLine($"Ship Position: X={_playerShip.Position.X:F1} Y={_playerShip.Position.Y:F1} Z={_playerShip.Position.Z:F1}");
                Console.WriteLine($"Ship Velocity: X={_playerShip.Velocity.X:F1} Y={_playerShip.Velocity.Y:F1} Z={_playerShip.Velocity.Z:F1}");
                Console.WriteLine($"Speed: {_playerShip.Speed:F1} | Throttle: {_playerShip.GetThrottle() * 100:F0}%");
                Console.WriteLine($"Distance Traveled/sec: {distanceTraveled:F1} units");
                Console.WriteLine($"DeltaTime: {deltaTime:F4} | FPS: {(1.0f / deltaTime):F1}"); // NEW: Show framerate
                Console.WriteLine($"Camera Position: X={_camera.Position.X:F1} Y={_camera.Position.Y:F1} Z={_camera.Position.Z:F1}");

                // GOTO Debug Info
                if (_playerShip.IsGotoActive && _playerShip.CurrentGotoTarget != null) {
                    float gotoDistance = Vector3.Distance(_playerShip.Position, _playerShip.CurrentGotoTarget.Position);
                    Console.WriteLine($">>> GOTO ACTIVE: {_playerShip.CurrentGotoTarget.Name}");
                    Console.WriteLine($">>> Distance to Target: {gotoDistance:F1} units ({gotoDistance / 1000f:F2} km)");
                    Console.WriteLine($">>> Cruise: {(_playerShip.IsCruiseActive ? "ACTIVE" : "INACTIVE")}");

                }

                // NPC Debug Info
                Console.WriteLine($"--- NPC SHIPS: {_npcShips.Count} total ---");
                int aliveCount = 0;
                int destroyedCount = 0;
                foreach (var npc in _npcShips) {
                    if (npc.IsDestroyed)
                        destroyedCount++;
                    else
                        aliveCount++;
                }
                Console.WriteLine($"    Alive: {aliveCount}, Destroyed: {destroyedCount}");

                // Show first 3 NPC positions
                if (_npcShips.Count > 0) {
                    for (int i = 0; i < Math.Min(3, _npcShips.Count); i++) {
                        var npc = _npcShips[i];
                        float distToPlayer = Vector3.Distance(_playerShip.Position, npc.Position);
                        Console.WriteLine($"    NPC{i + 1} '{npc.Name}': Pos=({npc.Position.X:F0},{npc.Position.Y:F0},{npc.Position.Z:F0}) Speed={npc.Speed:F1} Dist={distToPlayer:F0} IsDestroyed={npc.IsDestroyed} HasModel={npc.Model != null}");
                    }
                }
                Console.WriteLine($"======================================");

                _lastPlayerPosition = _playerShip.Position;
            }

            // NOTE: ESC now handled in Ship.cs - cancels cruise/GOTO instead of exiting
            // To exit the game, close the window or press Alt+F4

            // Update PlanetManager
            _planetManager?.Update(gameTime);

            // Update StationManager (if needed)
            _stationManager?.Update(gameTime);

            // Station worlds are populated at a lifecycle boundary. Give a
            // missing final trade station one bounded post-load retry rather
            // than allocating or scanning for it every frame.
            if (_tradePlanNavigationRetryQueued)
            {
                _tradePlanNavigationRetryQueued = false;
                _tradePlanNavigationRetryAttempts++;
                PlotTradePlanNavigation(showNotification: false);
            }

            // Toggle turret view with H
            if (keyboardState.IsKeyDown(Keys.H) && _prevKeys.IsKeyUp(Keys.H)) {
                _camera.ToggleTurretView();
                _notificationManager.ShowMessage(_camera.GetCurrentViewName());
            }

            // Set rear view with V (hold to show)

            if (!_camera.IsRearViewActive && keyboardState.IsKeyDown(Keys.V)) {
                _camera.SetRearView(true);
                Console.WriteLine("_camera.SetRearView(true);");
            } else if (_camera.IsRearViewActive && keyboardState.IsKeyUp(Keys.V)) {
                _camera.SetRearView(false);
                Console.WriteLine("_camera.SetRearView(false);");
            }
            //_camera.SetRearView(keyboardState.IsKeyDown(Keys.V) && !keyboardState.IsKeyDown(Keys.LeftControl));
            //if (keyboardState.IsKeyDown(Keys.V) && _prevKeys.IsKeyUp(Keys.V) && !keyboardState.IsKeyDown(Keys.LeftControl))
            //{
            //_notificationManager.ShowMessage(_camera.GetCurrentViewName());
            //}
            //else if (keyboardState.IsKeyUp(Keys.V) && _prevKeys.IsKeyDown(Keys.V) && !keyboardState.IsKeyDown(Keys.LeftControl))
            //{
            //_notificationManager.ShowMessage(_camera.GetCurrentViewName());
            //}

            // Cycle views with Ctrl+V
            //if (keyboardState.IsKeyDown(Keys.V) && _prevKeys.IsKeyUp(Keys.V) && keyboardState.IsKeyDown(Keys.LeftControl))
            //{
            //_camera.CycleView();
            //_notificationManager.ShowMessage(_camera.GetCurrentViewName());
            //}

            // Turret view controls (mouse or arrow keys)
            if (_camera.IsTurretViewActive) {
                float turretSensitivity = 2f * deltaTime;
                float yawDelta = 0f;
                float pitchDelta = 0f;

                // Mouse input (if not in mouse flight mode)
                if (!_playerShip.IsFreeFlightMode && mouseState.LeftButton == ButtonState.Pressed) {
                    Vector2 screenCenter = new Vector2(GraphicsDevice.Viewport.Width / 2f, GraphicsDevice.Viewport.Height / 2f);
                    Vector2 mousePos = new Vector2(mouseState.X, mouseState.Y);
                    Vector2 mouseDelta = mousePos - screenCenter;
                    yawDelta = mouseDelta.X * 0.001f;
                    pitchDelta = -mouseDelta.Y * 0.001f;
                }
                // Arrow key input
                if (keyboardState.IsKeyDown(Keys.Left)) yawDelta -= turretSensitivity;
                if (keyboardState.IsKeyDown(Keys.Right)) yawDelta += turretSensitivity;
                if (keyboardState.IsKeyDown(Keys.Up)) pitchDelta += turretSensitivity;
                if (keyboardState.IsKeyDown(Keys.Down)) pitchDelta -= turretSensitivity;

                _camera.UpdateTurretView(yawDelta, pitchDelta);
            }

            // Update player ship
            _policeScanSystem?.HandleInput(
                keyboardState,
                _prevKeys,
                _playerShip,
                _playerCredits,
                _reputationManager,
                _notificationManager,
                Console.WriteLine);
            _playerShip.Update(gameTime, keyboardState, _camera.IsRearViewActive);

            if (keyboardState.IsKeyDown(Keys.J) && _prevKeys.IsKeyUp(Keys.J))
            {
                bool jettisoned = _policeScanSystem?.TryJettisonContraband(
                    _playerShip,
                    _lootManager,
                    _notificationManager,
                    Console.WriteLine) == true;
                if (jettisoned && _missionManager?.ActiveMission?.Type == MissionType.ContrabandSmuggling)
                {
                    _missionManager.ActiveMission.SmugglingJettisonedQuantity = Math.Max(0,
                        _missionManager.ActiveMission.SmugglingJettisonedQuantity + _policeScanSystem.LastJettisonedQuantity);
                }
            }

            // Phase 78: deliberate lawful surrender to Liberty Police. The
            // action is intentional (edge-triggered S key) and only offered
            // while the canonical fugitive authority is active. Passive
            // proximity to Police never surrenders automatically. The
            // transaction is atomic: on success the pursuit resolves and one
            // bounded notification is shown; on failure the fugitive state is
            // left unchanged and the player is told why.
            if (keyboardState.IsKeyDown(Keys.S) && _prevKeys.IsKeyUp(Keys.S) &&
                _policeFugitiveManager?.IsActive == true)
            {
                bool surrendered = PoliceFugitiveSurrenderService.TrySurrender(
                    _policeFugitiveManager,
                    _reputationManager,
                    _playerShip,
                    _npcShips,
                    _playerCredits,
                    Console.WriteLine,
                    out _,
                    out string surrenderFailure,
                    _policeScanSystem);
                if (!surrendered)
                {
                    _notificationManager?.ShowMessage(surrenderFailure, 3f);
                }
            }

            HandleCountermeasureLaunchInput();
            HandleMineLaunchInput();
            _countermeasureSystem?.Update(gameTime);

            _trafficManager?.Update(gameTime, _playerShip, _reputationManager, Console.WriteLine);
            _piracyDemand?.Update(deltaTime, _playerShip);
            _npcPirateCargoDemand?.Update(deltaTime, _playerShip);
            _npcPirateCargoDemand?.TryInitiateDemand(_playerShip, out _);
            if (_trafficManager != null &&
                _trafficManager.TryDequeueCombatCommunication(out FactionCombatCommunicationRequest communication))
            {
                _notificationManager?.ShowMessage(communication.Text, 3f);
            }

            // FIX: Update NPC ships
            foreach (var npc in _npcShips) {
                npc.Update(gameTime, _damageSmokeParticles, _playerShip, _reputationManager);
            }

            using (_performanceDiagnostics.Measure("mission.world.update"))
            {
                _missionWorldManager?.Update(deltaTime, Console.WriteLine, _currentSystemIndex);
            }

            // Update lawful patrol scan loop
            _policeScanSystem?.Update(
                gameTime,
                _playerShip,
                _npcShips,
                _playerCredits,
                _reputationManager,
                _stationDockUI?.IsDocked == true,
                _playerShip?.IsTradeLaneTransit == true || _tradelaneManager?.IsInTransit == true,
                _notificationManager,
                Console.WriteLine);
            // Phase 71: connect Phase 70 interception to the scan/demand and
            // fugitive systems through one bounded encounter owner. This runs
            // before NPC weapons so hold-fire/escalation applies this frame.
            _policeContrabandStopCoordinator?.Update(
                _playerShip,
                _npcShips,
                _trafficManager,
                _policeScanSystem,
                _policeFugitiveManager,
                _reputationManager,
                Console.WriteLine);

            // Mine system: update mounted proximity mines against NPC ships
            if (_mineSystem != null) {
                List<MineSystem.MineDetonation> mineDetonations = _mineSystem.Update(
                    gameTime,
                    _npcShips,
                    npc => npc != null && !npc.IsDestroyed && (_reputationManager == null || _reputationManager.IsFactionCurrentlyHostile(npc.FactionId)));

                foreach (MineSystem.MineDetonation detonation in mineDetonations) {
                    _explosionParticles?.TriggerExplosion(detonation.Position, Vector3.Zero, intensity: 0.5f);
                    foreach (HitInfo hit in detonation.Hits) {
                        _hitImpactParticles.TriggerImpact(hit.Position, hit.Direction, hit.WeaponColor);
                    }
                }
            }

            // Update wrecks
            foreach (var wreck in _wrecks) {
                wreck.Update(gameTime);
            }

            // FIX: Update motion trail
            _motionTrail.Update(deltaTime, _playerShip.Position, _playerShip.Speed);

            // Update sun
            _sun.Update(gameTime);

            // Update lighting direction based on sun position
            _lightDirection = _sun.GetLightDirection(_playerShip.Position);

            // Update starfield lifecycle
            _starfield.Update(deltaTime);

            // Cycle starfield mode with B key
            if (keyboardState.IsKeyDown(Keys.B) && _prevKeys.IsKeyUp(Keys.B)) {
                _starfield.CycleMode();
                _notificationManager.ShowMessage($"Starfield: {_starfield.GetModeName()}");
                Console.WriteLine($"[STARFIELD] Mode changed to: {_starfield.GetModeName()}");
            }

            // Update mouse visibility based on flight mode
            IsMouseVisible = !_playerShip.IsFreeFlightMode;

            // Trigger camera shake when afterburner is activated - REMOVED to eliminate wiggle
            // if (_playerShip.AfterburnerJustActivated) {
            //     _camera.AddShake(0.2f, 4f);
            // }

            // Continuous mild shake while afterburner is active - REMOVED to eliminate wiggle
            // if (_playerShip.IsAfterburnerActive) {
            //     _camera.AddShake(0.03f, 8f);
            // }

            // Update camera shake
            _camera.UpdateShake(deltaTime);

            // Trade-lane travel widens the view as the lane accelerates the ship
            float laneIntensity = _tradelaneManager?.TransitVisualIntensity ?? 0f;
            _camera.SetFieldOfView(60f + 14f * laneIntensity);

            // Update camera to follow ship with more responsive smoothing
            _camera.Follow(_playerShip.Position, _playerShip.Forward, _playerShip.Up, 0.3f); // Increased from 0.1f to reduce flopping

            // Update engine trail with current throttle
            _engineTrail.Update(gameTime, _playerShip, _playerShip.GetThrottle());

            // Update engine glow (for pulsing effects)
            _engineGlow.Update(deltaTime);

            // Update cruise sparks (firefly particles during charge)
            _cruiseSparks.Update(gameTime, _playerShip);

            // Update charge particles (beam weapon charging effect)
            _chargeParticles.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

            // Emit charge particles if beam weapon is charging
            if (_weaponSystem.IsCharging()) {
                float chargeProgress = _weaponSystem.GetChargeProgress();
                _chargeParticles.EmitChargeParticles(_playerShip.Position, _playerShip.Orientation, chargeProgress);
            }

            // Update explosion particles
            _explosionParticles.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

            // Update damage smoke
            _damageSmokeParticles.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

            // Update hit impact particles
            _hitImpactParticles.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

            // Update weapon system
            _weaponSystem.Update(gameTime);

            // Trade-lane rings are authoritative infrastructure targets. The
            // weapon system owns projectile consumption; TradeLane owns the
            // damage threshold and Player attribution.
            _weaponSystem.CheckTradeLaneCollisions(
                _tradelaneManager?.GetTradeLanes() ?? new List<TradeLane>());

            // Set ship references for chain lightning
            List<object> allShips = new List<object>();
            foreach (var npc in _npcShips) {
                if (!npc.IsDestroyed) {
                    allShips.Add(npc);
                }
            }
            _weaponSystem.SetShipReferences(allShips);
            
            // Check projectile collisions with NPC ships
            foreach (var npc in _npcShips) {
                if (!npc.IsDestroyed) {
                    List<HitInfo> hits = _weaponSystem.CheckCollisions(npc.Position, npc.Radius, npc.Hull, npc.Shields, npc);

                    // Trigger impact effects for each hit
                    foreach (var hit in hits) {
                        _hitImpactParticles.TriggerImpact(hit.Position, hit.Direction, hit.WeaponColor);
                    }
                }
            }
            
            // Check lightning beam collisions (Wunderwafffle)
            _weaponSystem.CheckLightningCollisions(deltaTime);

            // NPC weapon system: fire at player and check collisions
            _npcWeaponSystem?.Update(gameTime, _npcShips, _playerShip);

            // Missile system: update mounted missile projectiles against NPC ships
            if (_missileSystem != null) {
                List<HitInfo> missileHits = _missileSystem.Update(gameTime, _npcShips, _countermeasureSystem);
                foreach (var hit in missileHits) {
                    _hitImpactParticles.TriggerImpact(hit.Position, hit.Direction, hit.WeaponColor);
                }
            }

            // Attribute every new actual player hit once. This is intentionally
            // after all player weapon systems so missile/mine/beam hits share
            // the same bounded hostility authority.
            if (_reputationManager != null)
            {
                foreach (NpcShip npc in _npcShips)
                {
                    _factionCombatConsequences.RecordPlayerDamage(npc);
                    _trafficManager?.NotifyPlayerDamage(npc, _playerShip);
                    _policeFugitiveManager?.NotifyPlayerDamage(npc, _playerShip, Console.WriteLine);
                }
            }

            // Update mission manager
            using (_performanceDiagnostics.Measure("mission.manager.update"))
            {
                _missionManager?.Update(deltaTime, _playerShip.Hull.IsDestroyed);
            }

            // Physical salvage: optional tractor pull plus automatic close-range
            // CargoHold pickup.
            if (_playerShip?.Hull?.IsDestroyed == true)
            {
              _playerTargetScan?.Reset();
              _lootManager?.Reset();
              _derelictRecovery?.ResetTransient();
              _npcPirateCargoDemand?.CancelActiveDemand("player destroyed");
              _pirateDemandHail?.ClearTransientState();
            }
            _lootManager?.Update(gameTime, _playerShip, keyboardState.IsKeyDown(Keys.P), _notificationManager, Console.WriteLine);
            UpdateDerelictInteraction(keyboardState);
            PruneInvalidNavSelection();
            UpdatePlayerTargetScan(deltaTime);
            UpdateFirstDockOnboarding((float)gameTime.ElapsedGameTime.TotalSeconds);

            // Update mission waypoint system (resolve targets, build paths, check proximity)
            using (_performanceDiagnostics.Measure("mission.waypoint.update"))
            {
                _missionWaypointSystem?.Update(
                    _playerShip.Position,
                    _spaceObjects,
                    _npcShips,
                    _tradelaneManager?.GetTradeLanes() ?? new List<TradeLane>(),
                    _jumpHoleManager?.GetJumpHoles() ?? new List<JumpHole>());
            }

            // Update mission marker animations
            _missionMarkerRenderer?.Update(deltaTime);
            _missionGuidanceHUD?.Update(deltaTime);

            // Update notification manager
            _notificationManager.Update(gameTime);

            // WEAPON SWITCHING with number keys
            if (keyboardState.IsKeyDown(Keys.D1) && _prevKeys.IsKeyUp(Keys.D1)) {
                _weaponSystem.CurrentWeapon = WeaponType.BlueDonut;
                _notificationManager.ShowMessage("Weapon: Blue Donut");
                Console.WriteLine("Switched to Blue Donut");
            } else if (keyboardState.IsKeyDown(Keys.D2) && _prevKeys.IsKeyUp(Keys.D2)) {
                _weaponSystem.CurrentWeapon = WeaponType.Fireball;
                _notificationManager.ShowMessage("Weapon: Fireball");
                Console.WriteLine("Switched to Fireball");
            } else if (keyboardState.IsKeyDown(Keys.D3) && _prevKeys.IsKeyUp(Keys.D3)) {
                _weaponSystem.CurrentWeapon = WeaponType.QuickBlaster;
                _notificationManager.ShowMessage("Weapon: Quick Blaster");
                Console.WriteLine("Switched to Quick Blaster");
            } else if (keyboardState.IsKeyDown(Keys.D4) && _prevKeys.IsKeyUp(Keys.D4)) {
                _weaponSystem.CurrentWeapon = WeaponType.ChargeBeam;
                _notificationManager.ShowMessage("Weapon: Charge Beam");
                Console.WriteLine("Switched to Charge Beam");
            } else if (keyboardState.IsKeyDown(Keys.D5) && _prevKeys.IsKeyUp(Keys.D5)) {
                _weaponSystem.CurrentWeapon = WeaponType.LaserBolt;
                _notificationManager.ShowMessage("Weapon: Laser Bolt");
                Console.WriteLine("Switched to Laser Bolt");
            } else if (keyboardState.IsKeyDown(Keys.D6) && _prevKeys.IsKeyUp(Keys.D6)) {
                _weaponSystem.CurrentWeapon = WeaponType.Wunderwafffle;
                _notificationManager.ShowMessage("Weapon: Wunderwafffle");
                Console.WriteLine("Switched to Wunderwafffle");
            }

            SyncMountedGunWeaponProfile();
            if (_playerShip?.IsTradeLaneTransit == true || _playerShip?.CruiseDrive.BlocksStandardWeapons == true)
            {
                _weaponSystem.SetFireAuthorization(false);
            }

            // RIGHT MOUSE BUTTON: Fire weapons or charge beam!
            if (mouseState.RightButton == ButtonState.Pressed) {
                // Calculate ship transform
                Matrix modelCorrection = Matrix.CreateRotationX(-MathHelper.PiOver2) * Matrix.CreateRotationY(MathHelper.Pi);
                Matrix shipTransform = modelCorrection * _playerShip.Orientation * Matrix.CreateTranslation(_playerShip.Position);

                // Get mouse cursor position in 3D world space
                Vector3 nearPoint = GraphicsDevice.Viewport.Unproject(
                    new Vector3(mouseState.X, mouseState.Y, 0),
                    _camera.Projection,
                    _camera.View,
                    Matrix.Identity
                );

                Vector3 farPoint = GraphicsDevice.Viewport.Unproject(
                    new Vector3(mouseState.X, mouseState.Y, 1),
                    _camera.Projection,
                    _camera.View,
                    Matrix.Identity
                );

                // Direction from near to far point (where mouse is aiming)
                Vector3 mouseAimDirection = Vector3.Normalize(farPoint - nearPoint);

                // Gun position at center front of ship
                Vector3 centerGunOffset = new Vector3(0f, 0f, 20f);
                Vector3 gunPosition = Vector3.Transform(centerGunOffset, shipTransform);

                // Continuously fire while holding - weapon system handles refire rate internally
                _weaponSystem.StartFiring(gunPosition, mouseAimDirection, _playerShip.Velocity);
            } else if (_prevMouseState.RightButton == ButtonState.Pressed) {
                // Mouse button released - stop firing
                _weaponSystem.StopFiring();
            }

            // LEFT MOUSE BUTTON: Click to select objects
            if (mouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released) {
                // Phase 83: an active pirate hail claims the click first so the
                // COMPLY/REFUSE controls route through the Phase 81 authority
                // instead of selecting a world object behind the panel.
                if (!HandlePirateDemandHailClick(mouseState) && !_playerShip.IsFreeFlightMode) {
                    HandleMouseClickSelection(mouseState);
                }
            }

            // Phase 84: tick presentation-only hail state (hover, focus reset,
            // acknowledgement beat). Never touches demand, cargo, or combat.
            _pirateDemandHail?.Update(mouseState, GraphicsDevice.Viewport.Width, deltaTime);

            HandleTargetingInput(keyboardState);
            HandleMissileLaunchInput();

            base.Update(gameTime);
        }

        /// <summary>
        /// Handle mouse click selection of objects in 3D space
        /// </summary>
        private void HandleMouseClickSelection(MouseState mouseState) {
            // Unproject mouse position into 3D world space
            Vector3 nearPoint = GraphicsDevice.Viewport.Unproject(
                new Vector3(mouseState.X, mouseState.Y, 0),
                _camera.Projection,
                _camera.View,
                Matrix.Identity
            );

            Vector3 farPoint = GraphicsDevice.Viewport.Unproject(
                new Vector3(mouseState.X, mouseState.Y, 1),
                _camera.Projection,
                _camera.View,
                Matrix.Identity
            );

            // Create ray from near to far point
            Vector3 rayDirection = Vector3.Normalize(farPoint - nearPoint);
            Vector3 rayStart = nearPoint;

            // Test collision with all space objects
            float closestDistance = float.MaxValue;
            int closestObjectIndex = -1;

            for (int i = 0; i < _spaceObjects.Count; i++) {
                SpaceObject obj = _spaceObjects[i];
                
                // Calculate click radius (object size + generous buffer)
                float clickRadius = obj.Radius + 200f;

                // Vector from ray start to object
                Vector3 toObject = obj.Position - rayStart;

                // Project object position onto ray
                float projectionLength = Vector3.Dot(toObject, rayDirection);

                if (projectionLength < 0) continue; // Object behind camera

                // Closest point on ray to object
                Vector3 closestPointOnRay = rayStart + rayDirection * projectionLength;

                // Distance from object to closest point on ray
                float distanceToRay = Vector3.Distance(obj.Position, closestPointOnRay);

                if (distanceToRay <= clickRadius) {
                    // This object was hit! Check if it's closest
                    float distanceToObject = Vector3.Distance(_playerShip.Position, obj.Position);
                    if (distanceToObject < closestDistance) {
                        closestDistance = distanceToObject;
                        closestObjectIndex = i;
                    }
                }
            }

            // Update selection and show feedback
            if (closestObjectIndex >= 0) {
                SpaceObject selectedObject = _spaceObjects[closestObjectIndex];
                SelectSpaceObjectTarget(selectedObject, "Left-click");
            }
        }

        private void HandleNpcShipDamaged(NpcShip attacker, NpcShip damagedShip, float damage)
        {
            _trafficManager?.NotifyNpcDamage(attacker, damagedShip, damage);
        }

        private void HandleNpcDestroyed(NpcShip destroyedShip) {
            _playerTargetScan?.NotifyTargetDestroyed(destroyedShip);
            _piracyDemand?.NotifyNpcDestroyed(destroyedShip);
            _npcPirateCargoDemand?.NotifyNpcDestroyed(destroyedShip);
            _policeContrabandStopCoordinator?.NotifyNpcDestroyed(destroyedShip);
            _policeFugitiveManager?.NotifyPlayerDamage(destroyedShip, _playerShip, Console.WriteLine);
            _factionCombatConsequences?.RecordPlayerDamage(destroyedShip);
            _factionCombatConsequences?.ApplyPlayerShipDestroyed(destroyedShip);
            _factionBountyRewards?.ProcessDestruction(destroyedShip, _simulationTimestampSeconds);

            // Trigger explosion effect
            _explosionParticles.TriggerExplosion(destroyedShip.Position, destroyedShip.Velocity, intensity: 1.0f);

            if (destroyedShip.TrafficBehavior == TrafficZoneBehaviorType.PirateAmbush &&
                destroyedShip.EncounterState == TrafficEncounterState.AttackingTrader)
            {
                _reputationManager?.AddReputation(FactionManager.NeutralCivilians, 0.04f, "pirate ambush defense");
                _reputationManager?.AddReputation(FactionManager.LibertyPolice, 0.02f, "pirate ambush defense");
                _playerCredits?.AddCredits(100);
                _notificationManager?.ShowMessage("Pirate destroyed");
                Console.WriteLine($"[TRAFFIC] Pirate destroyed: {destroyedShip.Name}");
            }

            // Mission ownership is notified before loot evaluation so a real
            // convoy transport can release its reserved cargo into a pod.
            _missionWorldManager?.NotifyNpcDestroyed(destroyedShip);
            _economicShipments?.NotifyTraderDestroyed(destroyedShip);
            _rogueSmuggling?.NotifyCarrierDestroyed(destroyedShip);
            _lootManager?.SpawnSalvageForDestroyedNpc(destroyedShip, Console.WriteLine);
            _economicShipments?.FinalizeDestroyedTrader(destroyedShip);
            _rogueSmuggling?.FinalizeDestroyedCarrier(destroyedShip);

            // Create a wreck where the NPC ship was destroyed
            if (_wreckModel != null) {
                var wreck = new Wreck(destroyedShip.Position, destroyedShip.Orientation, _wreckModel);
                _wrecks.Add(wreck);
                Console.WriteLine($"Wreck created at {wreck.Position}");
            }

            // Remove the destroyed ship from the list of targetable space objects
            _spaceObjects.Remove(destroyedShip);
            if (ReferenceEquals(GetSelectedSpaceObjectTarget(), destroyedShip) || ReferenceEquals(_selectedNavTarget, destroyedShip))
            {
                _selectedNavTarget = null;
                _selectedSpaceObjectIndex = -1;
                _selectedNavTargetContextLabel = string.Empty;
            }

            // Clean up NPC weapon system tracking
            _npcWeaponSystem?.RemoveNpc(destroyedShip);
            _trafficManager?.NotifyNpcDestroyed(destroyedShip);
        }

        private void HandleReputationChanged(ReputationChangeResult change)
        {
            if (change == null)
                return;

            // Phase 76: a Liberty Police attention-band transition is the
            // authoritative feedback for that mutation. When the observer
            // emits it, suppress the generic reputation line so the player is
            // told once. Hostility transitions return false and fall through
            // to the existing band/hostility feedback below.
            if (_policeAttentionTransitionNotifier?.TryObserve(change) == true)
                return;

            if (change.IsSecondaryEffect)
            {
                string sourceFactionName = string.IsNullOrWhiteSpace(change.SourceFactionId)
                    ? string.Empty
                    : _reputationManager?.FactionManager.GetFaction(change.SourceFactionId).DisplayName ??
                        FactionManager.GetFactionDisplayName(change.SourceFactionId);
                string sourceSuffix = string.IsNullOrWhiteSpace(sourceFactionName)
                    ? string.Empty
                    : $" for destroying {sourceFactionName}";
                string secondaryDirection = change.Increased ? "increased" : "decreased";
                _notificationManager?.ShowMessage(
                    $"{change.FactionDisplayName} reputation {secondaryDirection}: {ReputationManager.FormatStanding(change.Delta)}{sourceSuffix}",
                    3f);
                return;
            }

            if (change.Reason == ReputationChangeReason.ReputationBribe)
            {
                _notificationManager?.ShowMessage(
                    $"{change.FactionDisplayName} reputation improved: {ReputationManager.FormatStanding(change.OldValue)} → {ReputationManager.FormatStanding(change.NewValue)}",
                    3.5f);
                return;
            }

            if (change.BandChanged)
            {
                _notificationManager?.ShowMessage(
                    $"{change.FactionDisplayName.ToUpperInvariant()} NOW {ReputationPresentation.FormatBand(change.NewBand)}",
                    3.5f);
                return;
            }

            string direction = change.Increased ? "INCREASED" : "DECREASED";
            _notificationManager?.ShowMessage(
                $"REPUTATION {direction}: {change.FactionDisplayName} {ReputationManager.FormatStanding(change.Delta)}",
                3f);
        }

        private void HandleTemporaryHostilityChanged(TemporaryHostilityChange change)
        {
            if (change == null || _notificationManager == null)
                return;

            string factionName = _reputationManager?.FactionManager.GetFaction(change.FactionId).DisplayName
                ?? FactionManager.GetFactionDisplayName(change.FactionId);
            _notificationManager.ShowMessage(
                change.IsActive
                    ? $"{factionName.ToUpperInvariant()} TEMPORARILY HOSTILE"
                    : $"{factionName.ToUpperInvariant()} HOSTILITY CLEARED",
                3.5f);
        }

        /// <summary>
        /// Handle targeting input (T for all targets, function-key groups for target categories, G for GOTO)
        /// </summary>
        private void HandleTargetingInput(KeyboardState keyboardState) {
            bool tPressed = keyboardState.IsKeyDown(Keys.T) && _prevKeys.IsKeyUp(Keys.T);
            bool shiftT = tPressed && (keyboardState.IsKeyDown(Keys.LeftShift) || keyboardState.IsKeyDown(Keys.RightShift));
            bool ctrlT = tPressed && (keyboardState.IsKeyDown(Keys.LeftControl) || keyboardState.IsKeyDown(Keys.RightControl));
            bool shiftHeld = keyboardState.IsKeyDown(Keys.LeftShift) || keyboardState.IsKeyDown(Keys.RightShift);
            bool ctrlHeld = keyboardState.IsKeyDown(Keys.LeftControl) || keyboardState.IsKeyDown(Keys.RightControl);
            bool f1Pressed = keyboardState.IsKeyDown(Keys.F1) && _prevKeys.IsKeyUp(Keys.F1);
            bool f2Pressed = keyboardState.IsKeyDown(Keys.F2) && _prevKeys.IsKeyUp(Keys.F2);
            bool f4Pressed = keyboardState.IsKeyDown(Keys.F4) && _prevKeys.IsKeyUp(Keys.F4);
            bool f5Pressed = keyboardState.IsKeyDown(Keys.F5) && _prevKeys.IsKeyUp(Keys.F5);
            bool f7Pressed = keyboardState.IsKeyDown(Keys.F7) && _prevKeys.IsKeyUp(Keys.F7);
            bool gPressed = keyboardState.IsKeyDown(Keys.G) && _prevKeys.IsKeyUp(Keys.G);
            bool rPressed = keyboardState.IsKeyDown(Keys.R) && _prevKeys.IsKeyUp(Keys.R);
            bool yPressed = keyboardState.IsKeyDown(Keys.Y) && _prevKeys.IsKeyUp(Keys.Y);
            bool iPressed = keyboardState.IsKeyDown(Keys.I) && _prevKeys.IsKeyUp(Keys.I);

            if (rPressed && HasTradePlanResumeAvailable())
            {
                if (PlotTradePlanNavigation(showNotification: true))
                    _notificationManager?.ShowMessage("TRADE ROUTE RESUMED", 3f);
                return;
            }

            // T key: Cycle to next target
            if (tPressed && !shiftT && !ctrlT && _spaceObjects.Count > 0) {
                CycleSpaceObjectTargets(obj => obj != null, forward: true, "Target");
            }

            if (f1Pressed) {
                CycleSpaceObjectTargets(obj => obj is NpcShip npc && !npc.IsDestroyed && IsHostile(npc.FactionId), forward: !shiftHeld, "Hostile target");
            }

            if (f2Pressed && ctrlHeld) {
                TrySelectNearestDockableStation();
            }
            else if (f2Pressed) {
                CycleStationTargets(forward: !shiftHeld);
            }

            if (f4Pressed) {
                CycleCargoPodTargets(forward: !shiftHeld);
            }

            if (f5Pressed) {
                CycleMissionObjectiveTargets(forward: !shiftHeld);
            }

            if (f7Pressed) {
                SelectFirstMissionObjectiveTarget();
            }

            if (yPressed && _piracyDemand != null)
            {
                NpcShip trader = GetSelectedSpaceObjectTarget() as NpcShip;
                if (_piracyDemand.TryIssueDemand(_playerShip, trader, out string failureReason))
                {
                    _notificationManager?.ShowMessage("Demand cargo from targeted transport", 3f);
                }
                else if (!string.IsNullOrWhiteSpace(failureReason))
                {
                    _notificationManager?.ShowMessage(failureReason, 2.5f);
                }
            }

            if (_npcPirateCargoDemand != null)
            {
                _npcPirateCargoDemand.HandleInput(keyboardState, _prevKeys, _playerShip);
            }

            if (iPressed && _playerTargetScan != null)
            {
                NpcShip target = GetSelectedSpaceObjectTarget() as NpcShip;
                bool playerInTradeLaneTransit = _playerShip?.IsTradeLaneTransit == true ||
                    _tradelaneManager?.IsInTransit == true;
                if (_playerTargetScan.TryStartScan(
                    _playerShip,
                    target,
                    playerInTradeLaneTransit,
                    out string failureReason))
                {
                    _lastPlayerTargetScanFeedback = string.Empty;
                    _notificationManager?.ShowMessage("SCANNING TARGET", 2f);
                }
                else if (!string.IsNullOrWhiteSpace(failureReason))
                {
                    _lastPlayerTargetScanFeedback = failureReason;
                    _notificationManager?.ShowMessage(failureReason, 2.5f);
                }
            }

            // G key: GOTO selected target
            if (gPressed) {
                TryGotoSelectedTarget();
            }
        }

        private void UpdatePlayerTargetScan(float deltaSeconds, bool forcedTradeLaneTransit = false)
        {
            if (_playerTargetScan == null)
                return;

            NpcShip currentTarget = GetSelectedSpaceObjectTarget() as NpcShip;
            _playerTargetScan.NotifyTargetChanged(currentTarget);
            _playerTargetScan.Update(
                deltaSeconds,
                _playerShip,
                currentTarget,
                forcedTradeLaneTransit ||
                    _playerShip?.IsTradeLaneTransit == true ||
                    _tradelaneManager?.IsInTransit == true);

            string feedback = _playerTargetScan.FeedbackText;
            if (string.IsNullOrWhiteSpace(feedback))
            {
                _lastPlayerTargetScanFeedback = string.Empty;
            }
            else if (!string.Equals(feedback, _lastPlayerTargetScanFeedback, StringComparison.Ordinal))
            {
                _lastPlayerTargetScanFeedback = feedback;
                _notificationManager?.ShowMessage(feedback, 2f);
            }
        }

        private bool HasTradePlanResumeAvailable()
        {
            if (_tradePlanManager?.ActivePlan == null) return false;

            SpaceObject selected = GetSelectedNavTarget() as SpaceObject;
            if (_tradePlanNavigationTarget != null &&
                ReferenceEquals(selected, _tradePlanNavigationTarget) &&
                _playerShip?.IsGotoActive == true)
            {
                return false;
            }

            return _tradePlanNavigationTarget == null ||
                !ReferenceEquals(selected, _tradePlanNavigationTarget) ||
                _playerShip?.IsGotoActive != true;
        }

        private object GetSelectedNavTarget()
        {
            if (_selectedNavTarget != null)
            {
                return _selectedNavTarget;
            }

            if (_selectedSpaceObjectIndex >= 0 && _selectedSpaceObjectIndex < _spaceObjects.Count)
            {
                return _spaceObjects[_selectedSpaceObjectIndex];
            }

            return null;
        }

        private SpaceObject GetSelectedSpaceObjectTarget()
        {
            return GetSelectedNavTarget() as SpaceObject;
        }

        private CargoPod GetSelectedCargoPodTarget()
        {
            return GetSelectedNavTarget() as CargoPod;
        }

        private bool IsHostile(string factionId)
        {
            return _reputationManager == null || _reputationManager.IsFactionCurrentlyHostile(factionId);
        }

        private Station GetSelectedStationTarget()
        {
            return GetSelectedSpaceObjectTarget() as Station;
        }

        private List<Station> GetStationTargets()
        {
            return _stationManager?.GetStations() ?? _spaceObjects.OfType<Station>().ToList();
        }

        private bool TrySelectNearestDockableStation(string sourceLabel = "Nearest Dockable Station", bool showNotification = true)
        {
            if (_playerShip == null)
            {
                return false;
            }

            List<Station> stations = GetStationTargets();
            if (!DockNavigation.TryResolveNearestDockableStation(stations, _playerShip.Position, _reputationManager, out Station nearestStation, out float distance, out string failureReason))
            {
                _notificationManager?.ShowMessage("No dockable station found", 2f);
                Console.WriteLine($"[TARGETING] {sourceLabel} unavailable: {failureReason}");
                return false;
            }

            SelectSpaceObjectTarget(nearestStation, sourceLabel, sourceLabel, showNotification);
            Console.WriteLine($"[TARGETING] {sourceLabel} selected: {nearestStation.Name} at {distance / 1000f:F2}km");
            return true;
        }

        private bool CycleStationTargets(bool forward)
        {
            if (_playerShip == null)
            {
                return false;
            }

            List<Station> stations = DockNavigation.GetStationsSortedByDistance(GetStationTargets(), _playerShip.Position);
            if (stations.Count == 0)
            {
                _notificationManager?.ShowMessage("No stations");
                Console.WriteLine("[TARGETING] No stations found");
                return false;
            }

            Station currentTarget = GetSelectedStationTarget();
            int currentIndex = stations.FindIndex(candidate => ReferenceEquals(candidate, currentTarget));
            int nextIndex = forward
                ? (currentIndex >= 0 ? (currentIndex + 1) % stations.Count : 0)
                : (currentIndex >= 0 ? (currentIndex - 1 + stations.Count) % stations.Count : stations.Count - 1);

            SelectSpaceObjectTarget(stations[nextIndex], "Station target", "Station target");
            return true;
        }

        private Station ResolveDockAssistTarget()
        {
            if (_playerShip == null)
            {
                return null;
            }

            Station selectedStation = GetSelectedStationTarget();
            if (selectedStation != null && DockNavigation.IsDockableStation(selectedStation, _reputationManager))
            {
                return selectedStation;
            }

            if (DockNavigation.TryResolveNearestDockableStation(GetStationTargets(), _playerShip.Position, _reputationManager, out Station nearestStation, out _, out _))
            {
                return nearestStation;
            }

            return null;
        }

        private bool TryStartDockAssist(Station station, bool useNearestLabel)
        {
            if (_playerShip == null || station == null)
            {
                return false;
            }

            float distance = Vector3.Distance(_playerShip.Position, station.Position);
            string contextLabel = useNearestLabel ? "Nearest Dockable Station" : "Dock Assist Target";
            if (!ReferenceEquals(GetSelectedNavTarget(), station))
            {
                SelectSpaceObjectTarget(station, contextLabel, contextLabel);
            }
            else
            {
                _selectedNavTargetContextLabel = contextLabel;
            }

            if (!_playerShip.ActivateDockAssist(station))
            {
                Console.WriteLine($"[DOCK ASSIST] {_gotoAutopilot?.LastDockingDeniedReason ?? "Docking denied by station security"}");
                return false;
            }

            _notificationManager?.ShowMessage(
                distance <= station.DockingRange
                    ? $"Docking at {station.Name}"
                    : $"Approaching {station.Name}",
                2f);
            Console.WriteLine(
                distance <= station.DockingRange
                    ? $"[DOCK ASSIST] Starting final docking approach to {station.Name} ({distance:F0}m)"
                    : $"[DOCK ASSIST] Approaching {station.Name} at {distance / 1000f:F2}km");
            return true;
        }

        /// <summary>
        /// Real docking completion boundary. GotoAutopilot has already reached
        /// its docking node and disabled normal control before this is called.
        /// Unsupported GOTO destinations never reach this station-only path.
        /// </summary>
        private void HandleDockingCompleted()
        {
            _npcPirateCargoDemand?.CancelActiveDemand("player docked");
            _pirateDemandHail?.ClearTransientState();
            if (_gotoAutopilot?.Destination is not Station station)
            {
                Console.WriteLine("[DOCK] Completion ignored because the destination is not a supported station.");
                _playerShip?.RestoreFlightState(_playerShip.Position, _playerShip.Forward);
                return;
            }

            // An unresolved Police demand cannot be bypassed by reaching a
            // lawful station. Resolve it as flight before the normal docking
            // access authority evaluates the station.
            if (_policeScanSystem?.IsEnforcementDemandActive == true)
            {
                _policeScanSystem.TryFleeEnforcement(
                    _playerShip,
                    _playerCredits,
                    _reputationManager,
                    _notificationManager,
                    Console.WriteLine);
            }

            StationSession session = StationSession.CreateRealDocked(station, _playerShip, _currentSystemIndex);
            if (_stationDockUI?.DockAtStation(station) != true)
            {
                string dockDeniedReason = _stationDockUI?.LastDockingDeniedReason;
                Console.WriteLine($"[DOCK] Station context rejected after physical docking at {station.Name}; preserving ship and restoring flight.");
                _notificationManager?.ShowMessage(
                    string.IsNullOrWhiteSpace(dockDeniedReason)
                        ? "Docking denied by station security"
                        : dockDeniedReason,
                    3f);
                _playerShip?.RestoreFlightState(session.LaunchPosition, session.LaunchForward);
                _policeScanSystem?.Reset();
                _policeContrabandStopCoordinator?.Reset();
                return;
            }

            _policeScanSystem?.Reset();
            _policeContrabandStopCoordinator?.Reset();

            _tradeRouteValidation?.RecordDocking(station);

            TradePlan arrivingPlan = _tradePlanManager?.ActivePlan;
            bool isTradeDestination = arrivingPlan != null &&
                string.Equals(_commodityDealer?.MarketManager?.GetStationId(station), arrivingPlan.DestinationStationId, StringComparison.OrdinalIgnoreCase);
            if (_tradePlanManager?.NotifyDocked(station, out string tradeGuidance) == true)
            {
                _notificationManager?.ShowMessage(TradePlanPresentation.BuildArrivalMessage(arrivingPlan, isTradeDestination), 4f);
                if (!string.IsNullOrWhiteSpace(tradeGuidance))
                    _notificationManager?.ShowMessage(tradeGuidance, 4f);
                string marketUpdate = _tradePlanManager.ConsumeMarketUpdateMessage();
                if (!string.IsNullOrWhiteSpace(marketUpdate))
                    _notificationManager?.ShowMessage(marketUpdate, 4f);
            }

            _stationSession = session;
            if (!EnterStationSession(session, Keyboard.GetState()))
            {
                // The station UI is already in its docked state. Its normal
                // undock event routes through HandleUndock and the same safe
                // launch cleanup used by a successful boarding interaction.
                Console.WriteLine($"[DOCK] Failed to initialize station interior for {station.Name}; aborting safely.");
                _stationDockUI.Undock();
                return;
            }

            MarkFirstDockHintCompleted();
            Console.WriteLine($"[DOCK] Real docked station session active: {station.Name} / system {session.SystemIndex} / ship {_playerShip.DisplayName}");
        }

        private void InitializeTradeRouteValidation()
        {
            _tradeRouteValidationBootstrap = new TradeRouteValidationBootstrap(_config);
            if (!_tradeRouteValidationBootstrap.TryPrepare(
                    _commodityDealer,
                    _marketIntelligence,
                    _missionManager,
                    _playerCredits,
                    _playerShip,
                    _stationManager?.GetStations(),
                    out _tradeRouteValidationIdentity,
                    out string failureReason))
            {
                string message = $"[TRADE VALIDATION] BOOTSTRAP FAILED: {failureReason}";
                Console.WriteLine(message);
                throw new InvalidOperationException(message);
            }

            _tradeRouteValidation = new TradeRouteValidationDiagnostics(_tradeRouteValidationIdentity);
            _currentSystemIndex = _tradeRouteValidationIdentity.NewYork.SystemIndex;
            _playerShip.Position = _tradeRouteValidationIdentity.FortBush.GetDockingPoint();
            _playerShip.Velocity = Vector3.Zero;
            _playerShip.SetFacing(Vector3.Forward);
            _playerShip.Reset();

            if (_stationDockUI?.DockAtStation(_tradeRouteValidationIdentity.FortBush) != true)
            {
                string failure = _stationDockUI?.LastDockingDeniedReason;
                throw new InvalidOperationException(
                    $"[TRADE VALIDATION] BOOTSTRAP FAILED: Fort Bush could not enter the real station dock boundary. {failure}");
            }

            _stationSession = StationSession.CreateRealDocked(
                _tradeRouteValidationIdentity.FortBush,
                _playerShip,
                _currentSystemIndex);
            if (!EnterStationSession(_stationSession, Keyboard.GetState()))
            {
                _stationDockUI.Undock();
                throw new InvalidOperationException(
                    "[TRADE VALIDATION] BOOTSTRAP FAILED: the real Fort Bush station session could not initialize.");
            }

            MarkFirstDockHintCompleted();
            Console.WriteLine("[TRADE VALIDATION] Deterministic start prepared at real Fort Bush / New York.");
            Console.WriteLine("[TRADE VALIDATION] Ship: " + _playerShip.DisplayName +
                $" | cargo={_playerShip.CargoHold.UsedCapacity}/{_playerShip.CargoHold.MaxCapacity} | credits={_playerCredits.Credits:N0}");
            Console.WriteLine("[TRADE VALIDATION] Real IDs: " +
                $"station={_tradeRouteValidationIdentity.FortBushId}, destination={_tradeRouteValidationIdentity.RiversideId}, commodity={_tradeRouteValidationIdentity.FoodRations.Id}, " +
                $"transitions={_tradeRouteValidationIdentity.FirstTransition.TransitionId} -> {_tradeRouteValidationIdentity.SecondTransition.TransitionId}");
            Console.WriteLine("TRADE ROUTE VALIDATION");
            Console.WriteLine("1. Press 5 for Jobs, then M for Market Opportunities.");
            Console.WriteLine("2. Select Food Rations: Fort Bush -> Riverside Station; press R to Plot Route.");
            Console.WriteLine("3. Press 3 for Equipment, Tab to Commodity Trader, and buy Food Rations normally.");
            Console.WriteLine("4. Return to Hangar, press U to undock, follow GOTO, and press F4 at each real jump hole.");
            Console.WriteLine("5. Dock Riverside normally, open the trader, and sell the ordinary cargo.");
            _notificationManager?.ShowMessage("TRADE VALIDATION: 5=Jobs, M=market, R=plot; buy Food Rations", 12f);
        }

        private void HandleTradePlanChanged(TradePlan plan)
        {
            _tradeRouteValidation?.RecordPlanCreated(plan);
            _tradeRouteValidation?.RecordPlanChanged(plan);
            _tradeRouteValidation?.TryEmitPass();
        }

        private void HandleCommodityTransaction(CommodityTransaction transaction)
        {
            _tradeRouteValidation?.RecordTransaction(transaction, _commodityDealer, _playerCredits);
            if (_tradePlanManager?.ObserveTransaction(transaction, out string tradeMessage) != true)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(tradeMessage))
            {
                _notificationManager?.ShowMessage(tradeMessage, 4f);
            }

            if (_tradePlanManager.ActivePlan?.Stage == TradePlanStage.GoToDestination)
            {
                PlotTradePlanNavigation(showNotification: true);
            }
            else if (_tradePlanManager.ActivePlan == null && _tradePlanManager.LastCompletedPlan != null)
            {
                ClearTradePlanNavigation();
            }

            _tradeRouteValidation?.TryEmitPass();
        }

        private bool PlotTradePlanNavigation(bool showNotification = true)
        {
            TradePlan plan = _tradePlanManager?.ActivePlan;
            if (plan == null || string.IsNullOrWhiteSpace(plan.NextStationId))
            {
                return false;
            }

            if (_stationDockUI?.IsDocked == true)
            {
                _notificationManager?.ShowMessage($"Trade route ready: undock to depart for {plan.NextStationName}.", 3f);
                return false;
            }

            if (!_tradePlanManager.TryPlanNavigation(
                    _currentSystemIndex,
                    out TradePlanNavigationState routeState,
                out string failureReason))
            {
                string routeMessage = routeState?.Status == TradePlanRouteStatus.Unavailable
                    ? "TRADE ROUTE UNAVAILABLE"
                    : "TRADE ROUTE UNAVAILABLE";
                _notificationManager?.ShowMessage(routeMessage, 3f);
                Console.WriteLine($"[TRADE PLAN] Navigation held: {routeMessage}; final={plan.NextStationId}; system={_currentSystemIndex}");
                return false;
            }

            if (routeState.Status == TradePlanRouteStatus.TransitionRequired)
            {
                JumpHole jumpHole = _jumpHoleManager?.GetJumpHoles()?.FirstOrDefault(candidate =>
                    candidate != null && string.Equals(candidate.Config?.Name, routeState.NextTransition?.TransitionName, StringComparison.OrdinalIgnoreCase));
                if (jumpHole == null)
                {
                    const string missingTransition = "TRADE ROUTE UNAVAILABLE";
                    _notificationManager?.ShowMessage(missingTransition, 3f);
                    Console.WriteLine($"[TRADE PLAN] Missing transition {routeState.CurrentTransitionId} in system {_currentSystemIndex}; final={plan.NextStationId}");
                    return false;
                }

                SelectSpaceObjectTarget(jumpHole, "Trade plan", "TRADE ROUTE", showNotification);
                _tradePlanNavigationTarget = jumpHole;
                _tradePlanNavigationRetryQueued = false;
                _tradePlanNavigationRetryAttempts = 0;
                _playerShip?.ActivateGoto(jumpHole);
                if (showNotification)
                {
                    string destinationSystem = GetSystemDisplayName(routeState.NextTransition.DestinationSystemIndex);
                    string jumpLabel = routeState.RemainingHopCount == 1
                        ? "1 JUMP REMAINS"
                        : $"{routeState.RemainingHopCount:N0} JUMPS REMAIN";
                    _notificationManager?.ShowMessage(
                        $"NEXT: JUMP TO {destinationSystem.ToUpperInvariant()} - {jumpLabel}",
                        3f);
                }
                return true;
            }

            if (!TradePlanNavigation.TryResolveNextStation(
                    plan,
                    _stationManager?.GetStations(),
                    _commodityDealer?.MarketManager,
                    out Station station,
                    out failureReason))
            {
                _notificationManager?.ShowMessage($"NEXT: DOCK AT {plan.NextStationName.ToUpperInvariant()}", 3f);
                Console.WriteLine($"[TRADE PLAN] Final station not yet loaded: {plan.NextStationId}; {failureReason}");
                QueueTradePlanNavigationRetry();
                return false;
            }

            SelectSpaceObjectTarget(station, "Trade plan", "TRADE ROUTE", showNotification);
            _tradePlanNavigationTarget = station;
            _tradePlanNavigationRetryQueued = false;
            _tradePlanNavigationRetryAttempts = 0;
            _playerShip?.ActivateGoto(station);
            if (showNotification && routeState.Status == TradePlanRouteStatus.LocalStation)
            {
                _notificationManager?.ShowMessage($"FINAL SYSTEM REACHED: {station.Name}", 3f);
            }
            return true;
        }

        private void QueueTradePlanNavigationRetry()
        {
            if (_tradePlanNavigationRetryAttempts >= 1) return;
            _tradePlanNavigationRetryQueued = true;
        }

        private void ClearTradePlanNavigation()
        {
            bool ownsSelectedTarget = _tradePlanNavigationTarget != null &&
                ReferenceEquals(_selectedNavTarget, _tradePlanNavigationTarget) &&
                string.Equals(_selectedNavTargetContextLabel, "TRADE ROUTE", StringComparison.OrdinalIgnoreCase);

            if (ownsSelectedTarget)
            {
                _selectedNavTarget = null;
                _selectedSpaceObjectIndex = -1;
                _selectedNavTargetContextLabel = string.Empty;
                _playerShip?.CancelGoto(showNotification: false);
            }

            _tradePlanNavigationTarget = null;
            _tradePlanNavigationRetryQueued = false;
            _tradePlanNavigationRetryAttempts = 0;
            _tradePlanManager?.ClearNavigationState();
        }

        private bool HasActiveMissionObjective()
        {
            return _missionManager?.ActiveMissions?.Any(mission => mission != null && mission.Status == MissionStatus.Active) == true;
        }

        private bool ShouldShowFirstDockOnboarding()
        {
            if (_firstDockHintCompleted || _playerShip == null)
            {
                return false;
            }

            if (_stationDockUI?.IsDocked == true || _playerShip.IsGotoActive || _playerShip.IsDockAssistActive)
            {
                return false;
            }

            if (_systemMap?.IsVisible == true || _jumpHoleManager?.IsInTransit == true)
            {
                return false;
            }

            if (HasActiveMissionObjective())
            {
                return false;
            }

            return GetSelectedNavTarget() == null;
        }

        private void UpdateFirstDockOnboarding(float deltaSeconds)
        {
            if (!ShouldShowFirstDockOnboarding())
            {
                _firstDockHintElapsedSeconds = 0f;
                return;
            }

            if (_firstDockHintAutoSelectAttempted)
            {
                return;
            }

            _firstDockHintElapsedSeconds += Math.Max(0f, deltaSeconds);
            if (_firstDockHintElapsedSeconds < FirstDockHintAutoSelectDelaySeconds)
            {
                return;
            }

            _firstDockHintAutoSelectAttempted = true;
            TrySelectNearestDockableStation("First Dock", showNotification: false);
        }

        private void MarkFirstDockHintCompleted()
        {
            _firstDockHintCompleted = true;
            _firstDockHintElapsedSeconds = 0f;
            _firstDockHintAutoSelectAttempted = true;
        }

        private void PruneInvalidNavSelection()
        {
            if (_selectedNavTarget is CargoPod cargoPod)
            {
                if (_lootManager == null || !_lootManager.ActivePods.Contains(cargoPod))
                {
                    _selectedNavTarget = null;
                    _selectedSpaceObjectIndex = -1;
                    _selectedNavTargetContextLabel = string.Empty;
                    _playerTargetScan?.NotifyTargetChanged(null);
                }
                return;
            }

            if (_selectedNavTarget is SpaceObject spaceTarget && !_spaceObjects.Contains(spaceTarget))
            {
                _selectedNavTarget = null;
                _selectedSpaceObjectIndex = -1;
                _selectedNavTargetContextLabel = string.Empty;
                _playerTargetScan?.NotifyTargetChanged(null);
            }
        }

        private void SelectSpaceObjectTarget(SpaceObject target, string sourceLabel, string contextLabel = null, bool showNotification = true)
        {
            if (target == null)
            {
                return;
            }

            _selectedNavTarget = target;
            _selectedSpaceObjectIndex = _spaceObjects.IndexOf(target);
            _selectedNavTargetContextLabel = contextLabel ?? sourceLabel;
            _playerTargetScan?.NotifyTargetChanged(target as NpcShip);

            float distance = Vector3.Distance(_playerShip.Position, target.Position);
            if (showNotification)
            {
                _notificationManager?.ShowMessage($"Target: {target.Name}");
            }
            Console.WriteLine($"[TARGETING] {sourceLabel} selected: {target.Name} at {distance / 1000f:F2}km");
        }

        private void SelectCargoPodTarget(CargoPod target, string sourceLabel, string contextLabel = null)
        {
            if (target == null)
            {
                return;
            }

            Commodity commodity = target.GetCommodity();
            string label = commodity != null ? $"{commodity.Name} x{target.Quantity}" : "Cargo Pod";
            _selectedNavTarget = target;
            _selectedSpaceObjectIndex = -1;
            _selectedNavTargetContextLabel = contextLabel ?? sourceLabel;
            _playerTargetScan?.NotifyTargetChanged(null);

            float distance = Vector3.Distance(_playerShip.Position, target.Position);
            _notificationManager?.ShowMessage($"Target: {label}");
            Console.WriteLine($"[TARGETING] {sourceLabel} selected: {label} at {distance / 1000f:F2}km");
        }

        private bool CycleSpaceObjectTargets(Func<SpaceObject, bool> predicate, bool forward, string selectionLabel)
        {
            if (_spaceObjects.Count == 0)
            {
                _notificationManager?.ShowMessage($"No {selectionLabel.ToLowerInvariant()}s");
                Console.WriteLine($"[TARGETING] No {selectionLabel.ToLowerInvariant()}s found");
                return false;
            }

            List<SpaceObject> candidates = _spaceObjects.Where(obj => obj != null && predicate(obj)).ToList();
            if (candidates.Count == 0)
            {
                _notificationManager?.ShowMessage($"No {selectionLabel.ToLowerInvariant()}s");
                Console.WriteLine($"[TARGETING] No {selectionLabel.ToLowerInvariant()}s found");
                return false;
            }

            SpaceObject currentTarget = GetSelectedSpaceObjectTarget();
            int currentIndex = candidates.FindIndex(candidate => ReferenceEquals(candidate, currentTarget));
            int nextIndex;

            if (forward)
            {
                nextIndex = currentIndex >= 0 ? (currentIndex + 1) % candidates.Count : 0;
            }
            else
            {
                nextIndex = currentIndex >= 0 ? (currentIndex - 1 + candidates.Count) % candidates.Count : candidates.Count - 1;
            }

            SelectSpaceObjectTarget(candidates[nextIndex], selectionLabel);
            return true;
        }

        private bool CycleCargoPodTargets(bool forward)
        {
            if (_lootManager == null || _lootManager.ActivePods.Count == 0)
            {
                _notificationManager?.ShowMessage("No loot pods");
                Console.WriteLine("[TARGETING] No loot pods found");
                return false;
            }

            List<CargoPod> candidates = _lootManager.ActivePods
                .Where(pod => pod != null && !pod.IsExpired)
                .ToList();
            if (candidates.Count == 0)
            {
                _notificationManager?.ShowMessage("No loot pods");
                Console.WriteLine("[TARGETING] No loot pods found");
                return false;
            }

            CargoPod currentTarget = GetSelectedCargoPodTarget();
            int currentIndex = candidates.FindIndex(candidate => ReferenceEquals(candidate, currentTarget));
            int nextIndex = forward
                ? (currentIndex >= 0 ? (currentIndex + 1) % candidates.Count : 0)
                : (currentIndex >= 0 ? (currentIndex - 1 + candidates.Count) % candidates.Count : candidates.Count - 1);

            SelectCargoPodTarget(candidates[nextIndex], forward ? "Loot pod" : "Loot pod");
            return true;
        }

        private bool CycleMissionObjectiveTargets(bool forward)
        {
            if (_missionManager == null || _missionManager.ActiveMissions.Count == 0)
            {
                _notificationManager?.ShowMessage("No mission objectives");
                Console.WriteLine("[TARGETING] No mission objectives found");
                return false;
            }

            List<SpaceObject> candidates = GetResolvedMissionObjectiveTargets();
            if (candidates.Count == 0)
            {
                _notificationManager?.ShowMessage("No mission objectives");
                Console.WriteLine("[TARGETING] No resolved mission objectives found");
                return false;
            }

            SpaceObject currentTarget = GetSelectedSpaceObjectTarget();
            int currentIndex = candidates.FindIndex(candidate => ReferenceEquals(candidate, currentTarget));
            int nextIndex = forward
                ? (currentIndex >= 0 ? (currentIndex + 1) % candidates.Count : 0)
                : (currentIndex >= 0 ? (currentIndex - 1 + candidates.Count) % candidates.Count : candidates.Count - 1);

            SelectSpaceObjectTarget(candidates[nextIndex], "Mission objective");
            return true;
        }

        private void SelectFirstMissionObjectiveTarget()
        {
            List<SpaceObject> candidates = GetResolvedMissionObjectiveTargets();
            if (candidates.Count == 0)
            {
                _notificationManager?.ShowMessage("No mission objective target");
                Console.WriteLine("[TARGETING] No mission objective target could be resolved");
                return;
            }

            SelectSpaceObjectTarget(candidates[0], "Mission objective");
        }

        private List<SpaceObject> GetResolvedMissionObjectiveTargets()
        {
            var candidates = new List<SpaceObject>();
            if (_missionManager?.ActiveMissions == null)
            {
                return candidates;
            }

            foreach (Mission mission in _missionManager.ActiveMissions)
            {
                if (mission == null || mission.Status != MissionStatus.Active)
                {
                    continue;
                }

                if (NavTargeting.TryResolveMissionObjective(mission, _spaceObjects, _npcShips, out SpaceObject resolvedTarget, out _)
                    && resolvedTarget != null &&
                    !candidates.Any(candidate => ReferenceEquals(candidate, resolvedTarget)))
                {
                    candidates.Add(resolvedTarget);
                }
            }

            return candidates;
        }

        private bool TryGotoSelectedTarget()
        {
            object target = GetSelectedNavTarget();
            if (target is SpaceObject spaceTarget)
            {
                bool overridingTradeRoute = _tradePlanManager?.ActivePlan != null &&
                    (_tradePlanNavigationTarget == null || !ReferenceEquals(spaceTarget, _tradePlanNavigationTarget));
                _selectedNavTarget = spaceTarget;
                _selectedSpaceObjectIndex = _spaceObjects.IndexOf(spaceTarget);
                float distance = Vector3.Distance(_playerShip.Position, spaceTarget.Position);
                Console.WriteLine($"[TARGETING] GOTO requested: {spaceTarget.Name} at {distance / 1000f:F2}km");
                if (!_playerShip.ActivateGoto(spaceTarget))
                {
                    return false;
                }
                if (overridingTradeRoute)
                    _notificationManager?.ShowMessage(TradePlanPresentation.BuildPausedNavigationLine(), 4f);
                return true;
            }

            if (target is CargoPod cargoPod)
            {
                Commodity commodity = cargoPod.GetCommodity();
                EquipmentDefinition equipment = cargoPod.GetEquipment();
                ConsumableEquipmentDefinition consumable = cargoPod.GetConsumable();
                string label = equipment?.Name ?? consumable?.Name ?? commodity?.Name ?? "cargo pod";
                _notificationManager?.ShowMessage($"GOTO unavailable for {label}");
                Console.WriteLine($"[TARGETING] GOTO unavailable for cargo pod: {label}");
                return false;
            }

            _notificationManager?.ShowMessage("No target selected");
            Console.WriteLine("[TARGETING] GOTO requested with no target selected");
            return false;
        }

        private void HandleCountermeasureLaunchInput()
        {
            if (_playerShip == null || !_playerShip.ConsumeCountermeasureLaunchRequest())
            {
                return;
            }

            EquipmentDefinition dropper = _playerShip.GetPrimaryMountedCountermeasureDropper();
            if (dropper == null)
            {
                Console.WriteLine("[COUNTERMEASURE] No countermeasure dropper mounted.");
                _notificationManager?.ShowMessage("No countermeasure dropper mounted.", 2f);
                return;
            }

            if (_countermeasureSystem == null)
            {
                Console.WriteLine("[COUNTERMEASURE] Countermeasure system unavailable.");
                _notificationManager?.ShowMessage("Countermeasure system unavailable.", 2f);
                return;
            }

            if (_countermeasureSystem.TryDeploy(_playerShip, dropper, out string message))
            {
                _notificationManager?.ShowMessage(message, 1.5f);
            }
            else if (!string.IsNullOrWhiteSpace(message))
            {
                _notificationManager?.ShowMessage(message, 2f);
                if (!message.Contains("cooling down", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"[COUNTERMEASURE] {message}");
                }
            }
        }

        private void HandleMineLaunchInput()
        {
            if (_playerShip == null || !_playerShip.ConsumeMineLaunchRequest())
            {
                return;
            }

            EquipmentDefinition dropper = _playerShip.GetPrimaryMountedMineDropper();
            if (dropper == null)
            {
                Console.WriteLine("[MINE] No mine dropper mounted.");
                _notificationManager?.ShowMessage("No mine dropper mounted.", 2f);
                return;
            }

            if (_mineSystem == null)
            {
                Console.WriteLine("[MINE] Mine system unavailable.");
                _notificationManager?.ShowMessage("Mine system unavailable.", 2f);
                return;
            }

            if (_mineSystem.TryDeploy(_playerShip, dropper, out string message))
            {
                _notificationManager?.ShowMessage(message, 1.5f);
            }
            else if (!string.IsNullOrWhiteSpace(message))
            {
                _notificationManager?.ShowMessage(message, 2f);
            }
        }

        private void HandleMissileLaunchInput()
        {
            if (_playerShip == null || !_playerShip.ConsumeMissileLaunchRequest())
            {
                return;
            }

            EquipmentDefinition launcher = _playerShip.GetPrimaryMountedMissileLauncher();
            if (launcher == null)
            {
                Console.WriteLine("[MISSILE] No missile launcher mounted.");
                _notificationManager?.ShowMessage("No missile launcher mounted.", 2f);
                return;
            }

            if (_missileSystem == null)
            {
                Console.WriteLine("[MISSILE] Missile system unavailable.");
                _notificationManager?.ShowMessage("Missile system unavailable.", 2f);
                return;
            }

            NpcShip target = GetCurrentMissileTarget();
            Vector3 launchOrigin = GetMissileLaunchOrigin();

            if (_missileSystem.TryFire(_playerShip, launcher, target, launchOrigin, out string message))
            {
                _notificationManager?.ShowMessage(message, 1.5f);
            }
            else if (!string.IsNullOrWhiteSpace(message))
            {
                _notificationManager?.ShowMessage(message, 2f);
                if (!message.Contains("cooling down", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"[MISSILE] {message}");
                }
            }
        }

        private void HandleMissileSpoofed(object sender, MissileSpoofedEventArgs e)
        {
            if (_hitImpactParticles != null)
            {
                Vector3 impactDirection = e.CountermeasurePosition - e.MissilePosition;
                if (impactDirection.LengthSquared() < 0.0001f)
                {
                    impactDirection = Vector3.Up;
                }
                else
                {
                    impactDirection.Normalize();
                }

                _hitImpactParticles.TriggerImpact(e.CountermeasurePosition, impactDirection, new Color(255, 245, 140));
            }

            _notificationManager?.ShowMessage("MISSILE SPOOFED", 1.5f);
        }

        private Vector3 GetMissileLaunchOrigin()
        {
            Matrix modelCorrection = Matrix.CreateRotationX(-MathHelper.PiOver2) * Matrix.CreateRotationY(MathHelper.Pi);
            Matrix shipTransform = modelCorrection * _playerShip.Orientation * Matrix.CreateTranslation(_playerShip.Position);
            return Vector3.Transform(new Vector3(0f, 0f, 22f), shipTransform);
        }

        private NpcShip GetCurrentMissileTarget()
        {
            if (GetSelectedSpaceObjectTarget() is not NpcShip npcTarget ||
                npcTarget.IsDestroyed ||
                (_reputationManager != null && !_reputationManager.IsFactionCurrentlyHostile(npcTarget.FactionId)))
            {
                return null;
            }

            return npcTarget;
        }

        private string GetMissileTargetStatus()
        {
            return GetCurrentMissileTarget() != null ? "Locked" : "Dumbfire";
        }

        private string GetCountermeasureHudStatus()
        {
            EquipmentDefinition mountedCountermeasureDropper = _playerShip?.GetPrimaryMountedCountermeasureDropper();
            if (mountedCountermeasureDropper == null)
            {
                return "None Mounted";
            }

            if (_countermeasureSystem?.IsCoolingDown == true)
            {
                return $"Cooldown {_countermeasureSystem.CooldownRemaining:F1}s";
            }

            return "Ready";
        }

        private string GetMineHudStatus()
        {
            EquipmentDefinition mountedMineDropper = _playerShip?.GetPrimaryMountedMineDropper();
            if (mountedMineDropper == null)
            {
                return "None Mounted";
            }

            if (_mineSystem?.IsCoolingDown == true)
            {
                return $"Cooldown {_mineSystem.CooldownRemaining:F1}s";
            }

            return "Ready";
        }

        /// <summary>
        /// Handle input while docked at a station
        /// </summary>
        private void HandleDockedInput(KeyboardState keyboardState) {
            // Let ship dealer handle its own input first
            if (_stationDockUI?.CurrentArea == StationArea.ShipDealer) {
                bool purchased = _stationDockUI.HandleShipDealerInput(keyboardState, _prevKeys, _playerCredits, _playerShip);
                if (purchased) {
                    // Ship was purchased, notification already shown
                    return;
                }
            }

            // Let dealer handle its own input
            if (_stationDockUI?.CurrentArea == StationArea.Dealer) {
                bool handled = _stationDockUI.IsEquipmentDealerMode
                    ? _stationDockUI.HandleEquipmentDealerInput(keyboardState, _prevKeys, _playerCredits, _playerShip)
                    : _stationDockUI.HandleCommodityDealerInput(keyboardState, _prevKeys, _playerCredits, _playerShip);
                if (handled) {
                    return;
                }
            }

            // Let bar handle its own input (NPC dialogue)
            if (_stationDockUI?.CurrentArea == StationArea.Bar) {
                bool handled = _stationDockUI.HandleBarInput(keyboardState, _prevKeys, _playerCredits);
                if (handled) return;
            }

            // Let job board handle its own input
            if (_stationDockUI?.CurrentArea == StationArea.JobBoard) {
                bool handled = _stationDockUI.HandleJobBoardInput(keyboardState, _prevKeys);
                if (handled) return;
            }

            // Navigate between areas
            if (keyboardState.IsKeyDown(Keys.D1) && _prevKeys.IsKeyUp(Keys.D1)) {
                _stationDockUI?.NavigateToArea(StationArea.Hangar);
            } else if (keyboardState.IsKeyDown(Keys.D2) && _prevKeys.IsKeyUp(Keys.D2)) {
                _stationDockUI?.NavigateToArea(StationArea.Bar);
            } else if (keyboardState.IsKeyDown(Keys.D3) && _prevKeys.IsKeyUp(Keys.D3)) {
                _stationDockUI?.NavigateToArea(StationArea.Dealer);
            } else if (keyboardState.IsKeyDown(Keys.D4) && _prevKeys.IsKeyUp(Keys.D4)) {
                _stationDockUI?.NavigateToArea(StationArea.ShipDealer);
            } else if (keyboardState.IsKeyDown(Keys.D5) && _prevKeys.IsKeyUp(Keys.D5)) {
                _stationDockUI?.NavigateToArea(StationArea.JobBoard);
            } else if (keyboardState.IsKeyDown(Keys.D6) && _prevKeys.IsKeyUp(Keys.D6)) {
                _stationDockUI?.NavigateToArea(StationArea.Reputation);
            }

            // Undock with U key (only from hangar)
            if (keyboardState.IsKeyDown(Keys.U) && _prevKeys.IsKeyUp(Keys.U)) {
                if (_stationDockUI?.CurrentArea == StationArea.Hangar) {
                    _stationDockUI?.Undock();
                } else {
                    _notificationManager?.ShowMessage("Return to hangar to undock", 2f);
                }
            }
        }

        private void DrawCrosshair() {
            MouseState mouseState = Mouse.GetState();
            Vector2 mousePos = new Vector2(mouseState.X, mouseState.Y);

            // Crosshair size and style
            int size = 20;
            int thickness = 2;
            int gap = 8; // Gap in the center
            Color color = Color.Lime; // Bright green crosshair

            // Draw cross-style reticle
            // Horizontal line (left)
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X - size, (int)mousePos.Y - thickness / 2, size - gap, thickness), color);
            // Horizontal line (right)
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X + gap, (int)mousePos.Y - thickness / 2, size - gap, thickness), color);
            // Vertical line (top)
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X - thickness / 2, (int)mousePos.Y - size, thickness, size - gap), color);
            // Vertical line (bottom)
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X - thickness / 2, (int)mousePos.Y + gap, thickness, size - gap), color);

            // Center dot
            int dotSize = 3;
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X - dotSize / 2, (int)mousePos.Y - dotSize / 2, dotSize, dotSize), color);

            // Outer circle brackets for extra style
            int circleRadius = 30;
            int bracketLength = 8;
            int bracketThickness = 2;

            // Top bracket
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X - bracketThickness / 2, (int)mousePos.Y - circleRadius, bracketThickness, bracketLength), color * 0.6f);
            // Bottom bracket
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X - bracketThickness / 2, (int)mousePos.Y + circleRadius - bracketLength, bracketThickness, bracketLength), color * 0.6f);
            // Left bracket
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X - circleRadius, (int)mousePos.Y - bracketThickness / 2, bracketLength, bracketThickness), color * 0.6f);
            // Right bracket
            _spriteBatch.Draw(_pixel, new Rectangle((int)mousePos.X + circleRadius - bracketLength, (int)mousePos.Y - bracketThickness / 2, bracketLength, bracketThickness), color * 0.6f);
        }

        private void DrawCoordinates() {
            if (_font == null) return;

            string posText = $"POS: X: {_playerShip.Position.X:F1}   Y: {_playerShip.Position.Y:F1}   Z: {_playerShip.Position.Z:F1}";
            string velText = $"VEL: X: {_playerShip.Velocity.X:F1}   Y: {_playerShip.Velocity.Y:F1}   Z: {_playerShip.Velocity.Z:F1}";

            Vector2 posTextSize = _font.MeasureString(posText);
            Vector2 velTextSize = _font.MeasureString(velText);

            float maxWidth = Math.Max(posTextSize.X, velTextSize.X);
            float totalHeight = posTextSize.Y + velTextSize.Y;

            Vector2 position = new Vector2(
                (GraphicsDevice.Viewport.Width - maxWidth) / 2,
                GraphicsDevice.Viewport.Height - totalHeight - 180 // Above the Freelancer HUD bars
            );

            Rectangle background = new Rectangle(
                (int)position.X - 10,
                (int)position.Y - 5,
                (int)maxWidth + 20,
                (int)totalHeight + 10
            );
            _spriteBatch.Draw(_pixel, background, Color.Black * 0.7f);

            _spriteBatch.DrawString(_font, posText, position, Color.White);
            _spriteBatch.DrawString(_font, velText, position + new Vector2(0, posTextSize.Y), Color.White);
        }

        private void DrawCurrentTargetDisplay() {
            object selectedTarget = GetSelectedNavTarget();
            if (selectedTarget == null || _playerShip == null)
                return;

            Mission missionContext = NavTargeting.FindMissionForTarget(_missionManager, selectedTarget);
            if (!NavTargeting.TryBuildHudData(selectedTarget, _playerShip.Position, _reputationManager, _factionManager, missionContext, out NavTargetHudData hud, out string hudFailureReason))
            {
                if (!string.IsNullOrWhiteSpace(hudFailureReason))
                {
                    Console.WriteLine($"[TARGETING] HUD data unavailable: {hudFailureReason}");
                }
                return;
            }

            if (_font == null)
            {
                return;
            }

            // Draw target info at top center of screen
            int screenCenterX = GraphicsDevice.Viewport.Width / 2;
            int topY = 20;

            List<string> textLines = new List<string>();
            string targetHeader = string.IsNullOrWhiteSpace(_selectedNavTargetContextLabel) ? "TARGET" : _selectedNavTargetContextLabel;
            textLines.Add(hud.Name);
            textLines.Add($"Type: {hud.TypeLabel}");
            if (!string.IsNullOrWhiteSpace(hud.MissionLabel))
            {
                textLines.Add(hud.MissionLabel);
            }
            if (!string.IsNullOrWhiteSpace(hud.FactionLabel))
            {
                textLines.Add($"Faction: {hud.FactionLabel}");
            }
            if (!string.IsNullOrWhiteSpace(hud.StandingLabel))
            {
                textLines.Add($"Standing: {hud.StandingLabel}");
            }
            if (!string.IsNullOrWhiteSpace(hud.DispositionLabel))
            {
                textLines.Add($"Disposition: {hud.DispositionLabel}");
            }
            if (!string.IsNullOrWhiteSpace(hud.StatusLabel))
            {
                textLines.Add($"Status: {hud.StatusLabel}");
            }

            List<string> scanLines = BuildPlayerTargetScanHudLines(selectedTarget as NpcShip);
            textLines.AddRange(scanLines);

            Station stationTarget = selectedTarget as Station;
            bool isDockAssistTarget = stationTarget != null &&
                _playerShip.IsDockAssistActive &&
                ReferenceEquals(_playerShip.CurrentDockAssistTarget, stationTarget);

            if (stationTarget != null && DockNavigation.TryBuildDockAssistHudData(stationTarget, _playerShip.Position, isDockAssistTarget, out DockAssistHudData dockHud, out _))
            {
                textLines.Add(dockHud.StationLabel);
                textLines.Add(dockHud.DistanceLabel);
                textLines.Add(dockHud.DockRangeLabel);
                textLines.Add(dockHud.RangeDeltaLabel);
                textLines.Add(dockHud.GuidanceLabel);
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(hud.IntegrityLabel))
                {
                    textLines.Add(hud.IntegrityLabel);
                }
                textLines.Add($"Distance: {hud.DistanceLabel}");
            }

            if (_playerShip.IsGotoActive && _playerShip.CurrentGotoTarget != null)
            {
                string routeLabel = _playerShip.IsDockAssistActive ? "Dock assist" : "GOTO";
                string routeTarget = _playerShip.CurrentGotoTarget.Name ?? "Unknown Target";
                if (!ReferenceEquals(_playerShip.CurrentGotoTarget, selectedTarget))
                {
                    textLines.Add($"{routeLabel} destination: {routeTarget}");
                }
                else if (_playerShip.GotoAutopilot != null)
                {
                    textLines.Add($"{routeLabel} phase: {_playerShip.GotoAutopilot.CurrentNodeDescription}");
                }
            }

            float panelWidth = 0f;
            float panelHeight = 0f;
            foreach (string line in textLines)
            {
                Vector2 size = _font.MeasureString(line);
                panelWidth = Math.Max(panelWidth, size.X);
                panelHeight += size.Y + 2f;
            }

            panelWidth += 28f;
            panelHeight += 16f;

            Rectangle panel = new Rectangle(screenCenterX - (int)(panelWidth / 2f), topY, (int)panelWidth, (int)panelHeight);
            Color factionColor = hud.AccentColor;
            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.8f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 3), factionColor);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, 3, panel.Height), factionColor);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X + panel.Width - 3, panel.Y, 3, panel.Height), factionColor);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y + panel.Height - 3, panel.Width, 3), factionColor);

            // Target label
            _spriteBatch.DrawString(_font, targetHeader, new Vector2(20, 20), factionColor);

            Vector2 cursor = new Vector2(panel.X + 12, panel.Y + 8);
            _spriteBatch.DrawString(_font, hud.Name, cursor, Color.White);
            cursor.Y += _font.MeasureString(hud.Name).Y + 2f;
            _spriteBatch.DrawString(_font, $"Type: {hud.TypeLabel}", cursor, Color.LightGreen);
            cursor.Y += _font.MeasureString($"Type: {hud.TypeLabel}").Y + 2f;

            if (!string.IsNullOrWhiteSpace(hud.MissionLabel))
            {
                _spriteBatch.DrawString(_font, hud.MissionLabel, cursor, Color.Yellow);
                cursor.Y += _font.MeasureString(hud.MissionLabel).Y + 2f;
            }

            if (!string.IsNullOrWhiteSpace(hud.FactionLabel))
            {
                _spriteBatch.DrawString(_font, $"Faction: {hud.FactionLabel}", cursor, factionColor);
                cursor.Y += _font.MeasureString($"Faction: {hud.FactionLabel}").Y + 2f;
            }

            if (!string.IsNullOrWhiteSpace(hud.StandingLabel))
            {
                Color standingColor = _reputationManager != null && _reputationManager.IsFactionCurrentlyHostile(hud.FactionId) ? Color.IndianRed :
                    _reputationManager != null && _reputationManager.IsFriendly(hud.FactionId) ? Color.LightGreen : Color.LightGray;
                _spriteBatch.DrawString(_font, $"Standing: {hud.StandingLabel}", cursor, standingColor);
                cursor.Y += _font.MeasureString($"Standing: {hud.StandingLabel}").Y + 2f;
            }

            if (!string.IsNullOrWhiteSpace(hud.DispositionLabel))
            {
                FactionDisposition disposition = FactionDispositionEvaluator.Evaluate(hud.FactionId, _reputationManager);
                Color dispositionColor = FactionDispositionEvaluator.GetColor(disposition, Color.LightGray);
                _spriteBatch.DrawString(_font, $"Disposition: {hud.DispositionLabel}", cursor, dispositionColor);
                cursor.Y += _font.MeasureString($"Disposition: {hud.DispositionLabel}").Y + 2f;
            }

            if (!string.IsNullOrWhiteSpace(hud.StatusLabel))
            {
                _spriteBatch.DrawString(_font, $"Status: {hud.StatusLabel}", cursor, Color.Orange);
                cursor.Y += _font.MeasureString($"Status: {hud.StatusLabel}").Y + 2f;
            }

            if (!string.IsNullOrWhiteSpace(hud.IntegrityLabel))
            {
                _spriteBatch.DrawString(_font, hud.IntegrityLabel, cursor, Color.White);
                cursor.Y += _font.MeasureString(hud.IntegrityLabel).Y + 2f;
            }

            string distanceLine = $"Distance: {hud.DistanceLabel}";
            _spriteBatch.DrawString(_font, distanceLine, cursor, Color.Cyan);
            cursor.Y += _font.MeasureString(distanceLine).Y + 2f;

            foreach (string scanLine in scanLines)
            {
                Color scanColor = scanLine.StartsWith("SCANNING", StringComparison.Ordinal)
                    ? Color.Yellow
                    : scanLine.StartsWith("CARGO SCAN", StringComparison.Ordinal)
                        ? Color.LimeGreen
                        : Color.LightSkyBlue;
                _spriteBatch.DrawString(_font, scanLine, cursor, scanColor);
                cursor.Y += _font.MeasureString(scanLine).Y + 2f;
            }

            // Draw targeting reticle on the actual target or off-screen indicator
            Vector3 targetPosition = selectedTarget is SpaceObject targetSpaceObject
                ? targetSpaceObject.Position
                : selectedTarget is CargoPod cargoPod
                    ? cargoPod.Position
                    : Vector3.Zero;
            float distance = Vector3.Distance(_playerShip.Position, targetPosition);
            Vector3 screenPos3D = GraphicsDevice.Viewport.Project(targetPosition, _camera.Projection, _camera.View, Matrix.Identity);

            // Check if target is on screen
            bool isOnScreen = screenPos3D.Z >= 0 && screenPos3D.Z <= 1 &&
                             screenPos3D.X >= 0 && screenPos3D.X <= GraphicsDevice.Viewport.Width &&
                             screenPos3D.Y >= 0 && screenPos3D.Y <= GraphicsDevice.Viewport.Height;

            if (isOnScreen) {
                // Target is visible - draw reticle on it
                Vector2 targetScreenPos = new Vector2(screenPos3D.X, screenPos3D.Y);
                DrawTargetingReticle(targetScreenPos, distance);
            } else {
                // Target is off-screen - draw directional arrow at screen edge
                DrawOffScreenTargetIndicator(targetPosition, distance);
            }
        }

        private List<string> BuildPlayerTargetScanHudLines(NpcShip target)
        {
            List<string> lines = new();
            if (_playerTargetScan == null || target == null)
                return lines;

            if (_playerTargetScan.HasActiveScan && ReferenceEquals(_playerTargetScan.ActiveTarget, target))
            {
                lines.Add("SCANNING TARGET");
                lines.Add($"Cargo scan: {_playerTargetScan.ProgressSeconds:F1} / {PlayerTargetScanService.ScanDurationSeconds:F1}s");
                return lines;
            }

            PlayerTargetScanResult result = _playerTargetScan.GetResultFor(target);
            if (result == null)
                return lines;

            lines.Add("CARGO SCAN COMPLETE — LAST KNOWN");
            if (result.HasRoute)
            {
                lines.Add($"Route: {result.RouteLabel}");
                lines.Add($"Route risk: {result.Route.RouteRiskLabel} ({result.Route.RouteRisk}/100)");
                lines.Add($"Security: {result.SecurityLabel}");
            }
            if (!result.HasRegisteredCargo)
            {
                lines.Add("No registered cargo");
            }
            else if (result.IsCargoHoldEmpty)
            {
                lines.Add("Cargo hold empty");
            }
            else
            {
                foreach (PlayerTargetScanCargoEntry entry in result.Cargo)
                {
                    string contrabandLabel = entry.IsContraband ? " [CONTRABAND]" : string.Empty;
                    lines.Add($"{entry.DisplayName} x{entry.Quantity}{contrabandLabel}");
                }
                lines.Add($"Estimated cargo value: {result.EstimatedCargoValue:N0} CR (base price)");
            }

            return lines;
        }

        /// <summary>
        /// Draw an arrow at the edge of the screen pointing toward an off-screen target
        /// </summary>
        private void DrawOffScreenTargetIndicator(Vector3 targetWorldPos, float distance) {
            // Calculate direction from camera to target in screen space
            Vector3 targetDir = targetWorldPos - _camera.Position;
            targetDir.Normalize();

            // Transform direction to camera space
            Matrix viewMatrix = _camera.View;
            Vector3 targetCameraSpace = Vector3.TransformNormal(targetDir, viewMatrix);

            // Project to 2D screen direction (ignore depth)
            Vector2 screenDir = new Vector2(targetCameraSpace.X, -targetCameraSpace.Y);

            // Handle case where target is behind camera
            if (targetCameraSpace.Z > 0) {
                screenDir = -screenDir;
            }

            if (screenDir.LengthSquared() > 0.0001f) {
                screenDir.Normalize();
            } else {
                // Fallback if we can't determine direction
                screenDir = Vector2.UnitX;
            }

            // Calculate arrow position at screen edge
            int screenWidth = GraphicsDevice.Viewport.Width;
            int screenHeight = GraphicsDevice.Viewport.Height;
            int edgeMargin = 50; // Distance from screen edge

            Vector2 screenCenter = new Vector2(screenWidth / 2f, screenHeight / 2f);
            Vector2 arrowPos = screenCenter;

            // Find intersection with screen rectangle
            float halfWidth = screenWidth / 2f - edgeMargin;
            float halfHeight = screenHeight / 2f - edgeMargin;

            // Calculate which edge the arrow should be on
            float tx = (screenDir.X != 0) ? halfWidth / Math.Abs(screenDir.X) : float.MaxValue;
            float ty = (screenDir.Y != 0) ? halfHeight / Math.Abs(screenDir.Y) : float.MaxValue;
            float t = Math.Min(tx, ty);

            arrowPos = screenCenter + screenDir * t;

            // Calculate arrow rotation angle
            float arrowAngle = (float)Math.Atan2(screenDir.Y, screenDir.X);

            // Draw the arrow indicator
            Color arrowColor = Color.Orange;
            float pulse = (float)Math.Sin(DateTime.Now.TimeOfDay.TotalSeconds * 4.0) * 0.3f + 0.7f;
            arrowColor = arrowColor * pulse;

            DrawDirectionalArrow(arrowPos, arrowAngle, 30f, arrowColor);

            // Draw distance text near arrow
            if (_font != null) {
                string distText = $"{distance / 1000f:F1}km";
                Vector2 textSize = _font.MeasureString(distText);
                Vector2 textOffset = new Vector2(-textSize.X / 2, -35); // Above arrow

                // Adjust text position to stay on screen
                Vector2 textPos = arrowPos + textOffset;
                textPos.X = MathHelper.Clamp(textPos.X, 5, screenWidth - textSize.X - 5);
                textPos.Y = MathHelper.Clamp(textPos.Y, 5, screenHeight - textSize.Y - 5);

                _spriteBatch.DrawString(_font, distText, textPos, arrowColor * 0.8f);
            }
        }

        /// <summary>
        /// Draw a directional arrow pointing in a specific direction
        /// </summary>
        private void DrawDirectionalArrow(Vector2 position, float angle, float size, Color color) {
            // Arrow is drawn pointing right (0 radians), then rotated
            Vector2 direction = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
            Vector2 perpendicular = new Vector2(-direction.Y, direction.X);

            // Arrow vertices (triangle pointing right + tail)
            Vector2 tip = position + direction * size;
            Vector2 back = position - direction * (size * 0.4f);
            Vector2 topWing = position + perpendicular * (size * 0.5f);
            Vector2 bottomWing = position - perpendicular * (size * 0.5f);

            // Draw arrow body (triangle)
            int thickness = 4;

            // Arrow tip to top wing
            DrawLine(tip, topWing, thickness, color);
            // Arrow tip to bottom wing
            DrawLine(tip, bottomWing, thickness, color);
            // Top wing to back
            DrawLine(topWing, back, thickness, color);
            // Bottom wing to back
            DrawLine(bottomWing, back, thickness, color);

            // Draw arrow outline for visibility
            DrawLine(tip, topWing, thickness + 2, Color.Black * 0.5f);
            DrawLine(tip, bottomWing, thickness + 2, Color.Black * 0.5f);
            DrawLine(topWing, back, thickness + 2, Color.Black * 0.5f);
            DrawLine(bottomWing, back, thickness + 2, Color.Black * 0.5f);

            // Fill the arrow
            DrawTriangle(tip, topWing, back, color * 0.7f);
            DrawTriangle(tip, bottomWing, back, color * 0.7f);
        }

        /// <summary>
        /// Draw a line between two points
        /// </summary>
        private void DrawLine(Vector2 start, Vector2 end, int thickness, Color color) {
            Vector2 edge = end - start;
            float angle = (float)Math.Atan2(edge.Y, edge.X);
            float length = edge.Length();

            _spriteBatch.Draw(_pixel,
                new Rectangle((int)start.X, (int)start.Y, (int)length, thickness),
                null,
                color,
                angle,
                new Vector2(0, 0.5f),
                SpriteEffects.None,
                0);
        }

        /// <summary>
        /// Draw a filled triangle (simple approximation using rectangles)
        /// </summary>
        private void DrawTriangle(Vector2 p1, Vector2 p2, Vector2 p3, Color color) {
            // Simple triangle fill - draw lines from center to edges
            Vector2 center = (p1 + p2 + p3) / 3f;

            // Draw multiple lines to create a filled effect
            int steps = 8;
            for (int i = 0; i <= steps; i++) {
                float t = i / (float)steps;
                Vector2 edge1 = Vector2.Lerp(p1, p2, t);
                Vector2 edge2 = Vector2.Lerp(p1, p3, t);
                DrawLine(edge1, edge2, 2, color);
            }
        }

        private void DrawTargetingReticle(Vector2 center, float distance) {
            // Dynamic size based on distance
            float scale = MathHelper.Clamp(8000f / distance, 0.5f, 3.0f);
            int size = (int)(40 * scale);
            int thickness = 3;
            Color color = Color.Orange;

            // Animated pulsing effect
            float pulse = (float)Math.Sin(DateTime.Now.TimeOfDay.TotalSeconds * 3.0) * 0.3f + 0.7f;
            color = color * pulse;

            // Draw cross-hair reticle
            // Horizontal line
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - size, (int)center.Y - thickness / 2, size - 10, thickness), color);
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X + 10, (int)center.Y - thickness / 2, size - 10, thickness), color);

            // Vertical line
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - thickness / 2, (int)center.Y - size, thickness, size - 10), color);
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - thickness / 2, (int)center.Y + 10, thickness, size - 10), color);

            // Corner brackets (larger and more prominent)
            int bracketLen = (int)(30 * scale);
            int bracketThick = 4;

            // Top-left
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - size, (int)center.Y - size, bracketLen, bracketThick), color);
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - size, (int)center.Y - size, bracketThick, bracketLen), color);

            // Top-right
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X + size - bracketLen, (int)center.Y - size, bracketLen, bracketThick), color);
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X + size - bracketThick, (int)center.Y - size, bracketThick, bracketLen), color);

            // Bottom-left
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - size, (int)center.Y + size - bracketThick, bracketLen, bracketThick), color);
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - size, (int)center.Y + size - bracketLen, bracketThick, bracketLen), color);

            // Bottom-right
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X + size - bracketLen, (int)center.Y + size - bracketThick, bracketLen, bracketThick), color);
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X + size - bracketThick, (int)center.Y + size - bracketLen, bracketThick, bracketLen), color);

            // Center dot
            int dotSize = (int)(6 * scale);
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - dotSize / 2, (int)center.Y - dotSize / 2, dotSize, dotSize), color);
        }

        private void DrawStatusPanel() {
            int screenWidth = GraphicsDevice.Viewport.Width;
            int screenHeight = GraphicsDevice.Viewport.Height;

            // === FREELANCER-STYLE BOTTOM CENTER HUD ===
            // Four segmented bars: Shields (blue) | Hull (red) | Energy (green) | Thruster (orange)
            int totalBarWidth = 500;
            int barHeight = 16;
            int barSpacing = 4;
            int segmentCount = 20;
            int segmentGap = 2;
            int segmentWidth = (totalBarWidth - (segmentCount - 1) * segmentGap) / segmentCount;

            // Position: bottom center of screen
            int hudX = (screenWidth - totalBarWidth) / 2;
            int hudBottomMargin = 50;
            int hudY = screenHeight - hudBottomMargin - (barHeight * 4 + barSpacing * 3 + 60);

            // Background panel
            int panelPadding = 12;
            Rectangle panelBg = new Rectangle(
                hudX - panelPadding,
                hudY - panelPadding,
                totalBarWidth + panelPadding * 2,
                barHeight * 4 + barSpacing * 3 + panelPadding * 2 + 70
            );
            _spriteBatch.Draw(_pixel, panelBg, Color.Black * 0.75f);

            // Panel border (subtle metallic look)
            Color borderColor = new Color(60, 80, 100);
            _spriteBatch.Draw(_pixel, new Rectangle(panelBg.X, panelBg.Y, panelBg.Width, 2), borderColor);
            _spriteBatch.Draw(_pixel, new Rectangle(panelBg.X, panelBg.Y, 2, panelBg.Height), borderColor);
            _spriteBatch.Draw(_pixel, new Rectangle(panelBg.Right - 2, panelBg.Y, 2, panelBg.Height), borderColor);
            _spriteBatch.Draw(_pixel, new Rectangle(panelBg.X, panelBg.Bottom - 2, panelBg.Width, 2), borderColor);

            // --- SHIELD BAR (Blue) ---
            float shieldPercent = _playerShip.Shields?.ShieldPercentage ?? 0f;
            Color shieldColor = new Color(80, 160, 255);
            Color shieldDim = new Color(20, 40, 80);
            DrawSegmentedBar(hudX, hudY, totalBarWidth, barHeight, segmentCount, segmentGap, segmentWidth, shieldPercent, shieldColor, shieldDim);

            if (_font != null) {
                _spriteBatch.DrawString(_font, $"SHIELDS {_playerShip.Shields.CurrentShields:F0}/{_playerShip.Shields.MaxShields:F0}",
                    new Vector2(hudX + totalBarWidth + 10, hudY - 2), shieldColor);
            }

            // --- HULL BAR (Red) ---
            int hullBarY = hudY + barHeight + barSpacing;
            float hullPercent = _playerShip.Hull.HullPercentage;
            Color hullColor = new Color(220, 50, 50);
            Color hullDim = new Color(60, 15, 15);
            DrawSegmentedBar(hudX, hullBarY, totalBarWidth, barHeight, segmentCount, segmentGap, segmentWidth, hullPercent, hullColor, hullDim);

            if (_font != null) {
                _spriteBatch.DrawString(_font, $"HULL {_playerShip.Hull.CurrentHull:F0}/{_playerShip.Hull.MaxHull:F0}",
                    new Vector2(hudX + totalBarWidth + 10, hullBarY - 2), hullColor);
            }

            // --- ENERGY BAR (Green) ---
            int energyBarY = hullBarY + barHeight + barSpacing;
            float energyPercent = _playerShip.WeaponEnergy?.EnergyPercentage ?? 0f;
            Color energyColor = new Color(50, 220, 80);
            Color energyDim = new Color(15, 60, 20);
            DrawSegmentedBar(hudX, energyBarY, totalBarWidth, barHeight, segmentCount, segmentGap, segmentWidth, energyPercent, energyColor, energyDim);

            if (_font != null) {
                _spriteBatch.DrawString(_font, _playerShip.WeaponEnergy?.GetHudText() ?? "ENERGY 0/0",
                    new Vector2(hudX + totalBarWidth + 10, energyBarY - 2), energyColor);
            }

            // --- THRUSTER BAR (Orange) ---
            int thrusterBarY = energyBarY + barHeight + barSpacing;
            float thrusterPercent = _playerShip.ThrusterEnergy?.EnergyPercentage ?? 0f;
            Color thrusterColor = new Color(255, 150, 45);
            Color thrusterDim = new Color(80, 40, 10);
            DrawSegmentedBar(hudX, thrusterBarY, totalBarWidth, barHeight, segmentCount, segmentGap, segmentWidth, thrusterPercent, thrusterColor, thrusterDim);

            if (_font != null) {
                _spriteBatch.DrawString(_font, _playerShip.ThrusterEnergy?.GetHudText() ?? "THRUSTER 0/0",
                    new Vector2(hudX + totalBarWidth + 10, thrusterBarY - 2), thrusterColor);
            }

            // --- STATUS TEXT below bars ---
            int statusY = thrusterBarY + barHeight + 8;
            if (_font != null) {
                // Speed & throttle
                string speedText = $"SPD: {Math.Abs(_playerShip.Speed):F0}  THR: {_playerShip.GetThrottle() * 100:F0}%";
                Vector2 speedSize = _font.MeasureString(speedText);
                _spriteBatch.DrawString(_font, speedText,
                    new Vector2(hudX + (totalBarWidth - speedSize.X) / 2, statusY), Color.White * 0.8f);

                // Flight mode
                string modeText = _playerShip.GetFlightStatus();
                Vector2 modeSize = _font.MeasureString(modeText);
                _spriteBatch.DrawString(_font, modeText,
                    new Vector2(hudX + (totalBarWidth - modeSize.X) / 2, statusY + 18), Color.Yellow * 0.9f);

                int supplyY = statusY + 38;
                int nanobotCount = _playerShip.CombatConsumables?.Nanobots ?? 0;
                int batteryCount = _playerShip.CombatConsumables?.ShieldBatteries ?? 0;
                _spriteBatch.DrawString(_font, $"NANOBOTS {nanobotCount}",
                    new Vector2(hudX + 18, supplyY), Color.LimeGreen);
                _spriteBatch.DrawString(_font, $"SHIELD BATTERIES {batteryCount}",
                    new Vector2(hudX + 190, supplyY), Color.LightSkyBlue);
            }

            // --- LEFT SIDE: weapon & mode indicators ---
            int leftPanelX = 10;
            int leftPanelY = screenHeight - 270;
            Rectangle leftPanel = new Rectangle(leftPanelX, leftPanelY, 300, 250);
            _spriteBatch.Draw(_pixel, leftPanel, Color.Black * 0.6f);
            _spriteBatch.Draw(_pixel, new Rectangle(leftPanelX, leftPanelY, leftPanel.Width, 2), borderColor);
            _spriteBatch.Draw(_pixel, new Rectangle(leftPanelX, leftPanelY, 2, leftPanel.Height), borderColor);
            _spriteBatch.Draw(_pixel, new Rectangle(leftPanel.Right - 2, leftPanelY, 2, leftPanel.Height), borderColor);
            _spriteBatch.Draw(_pixel, new Rectangle(leftPanelX, leftPanel.Bottom - 2, leftPanel.Width, 2), borderColor);

            if (_font != null) {
                int ly = DrawMountedWeaponIndicator(leftPanelX, leftPanelY);
                DrawPoliceScanStatus(leftPanelX, ref ly);
                DrawPoliceFugitiveStatus(leftPanelX, ref ly);

                if (_weaponSystem != null && _weaponSystem.IsCharging()) {
                    float chargeProgress = _weaponSystem.GetChargeProgress();
                    _spriteBatch.DrawString(_font, $"CHARGING: {chargeProgress * 100:F0}%", new Vector2(leftPanelX + 10, ly), Color.Yellow);
                    ly += 18;
                    Rectangle chargeBarBg = new Rectangle(leftPanelX + 10, ly, 200, 10);
                    Rectangle chargeBarFill = new Rectangle(leftPanelX + 10, ly, (int)(200 * chargeProgress), 10);
                    _spriteBatch.Draw(_pixel, chargeBarBg, Color.DarkGray * 0.5f);
                    _spriteBatch.Draw(_pixel, chargeBarFill, Color.Lerp(Color.Yellow, Color.Red, chargeProgress));
                    ly += 16;
                }

                EquipmentDefinition mountedMissileLauncher = _playerShip?.GetPrimaryMountedMissileLauncher();
                string missileLauncherName = mountedMissileLauncher?.Name ?? "None Mounted";
                string missileTargetStatus = GetMissileTargetStatus();
                _spriteBatch.DrawString(_font, $"Missile: {missileLauncherName}", new Vector2(leftPanelX + 10, ly += 22),
                    mountedMissileLauncher != null ? Color.IndianRed : Color.LightGray);
                _spriteBatch.DrawString(_font, $"Target: {missileTargetStatus}", new Vector2(leftPanelX + 10, ly += 18),
                    missileTargetStatus == "Locked" ? Color.Cyan : Color.SandyBrown);

                string mineStatus = GetMineHudStatus();
                Color mineColor = string.Equals(mineStatus, "Ready", StringComparison.OrdinalIgnoreCase)
                    ? Color.Lime
                    : string.Equals(mineStatus, "None Mounted", StringComparison.OrdinalIgnoreCase)
                        ? Color.LightGray
                        : Color.Orange;
                _spriteBatch.DrawString(_font, $"Mine: {mineStatus}", new Vector2(leftPanelX + 10, ly += 18), mineColor);

                string countermeasureStatus = GetCountermeasureHudStatus();
                Color countermeasureColor = string.Equals(countermeasureStatus, "Ready", StringComparison.OrdinalIgnoreCase)
                    ? Color.Lime
                    : string.Equals(countermeasureStatus, "None Mounted", StringComparison.OrdinalIgnoreCase)
                        ? Color.LightGray
                        : Color.Orange;
                _spriteBatch.DrawString(_font, $"Countermeasure: {countermeasureStatus}", new Vector2(leftPanelX + 10, ly += 18), countermeasureColor);

                if (_playerShip.IsAfterburnerActive)
                    _spriteBatch.DrawString(_font, "AFTERBURNER", new Vector2(leftPanelX + 10, ly += 22), Color.OrangeRed);
                string cruiseHudText = _playerShip.CruiseHudText;
                Color cruiseHudColor = _playerShip.CruiseDrive.State switch
                {
                    CruiseDriveState.Charging => Color.Yellow,
                    CruiseDriveState.Active => Color.Cyan,
                    CruiseDriveState.Cooldown => Color.Orange,
                    _ => Color.LightGreen
                };
                _spriteBatch.DrawString(_font, cruiseHudText, new Vector2(leftPanelX + 10, ly += 22), cruiseHudColor);
                if (_playerShip.IsNewtonianMode)
                    _spriteBatch.DrawString(_font, "NEWTONIAN", new Vector2(leftPanelX + 10, ly += 22), Color.Lime);
                if (_camera.IsTurretViewActive)
                    _spriteBatch.DrawString(_font, "TURRET VIEW", new Vector2(leftPanelX + 10, ly += 22), Color.Orange);
                if (_playerShip.IsDockAssistActive && _playerShip.CurrentDockAssistTarget != null)
                    _spriteBatch.DrawString(_font, $"DOCK ASSIST: {_playerShip.CurrentDockAssistTarget.Name}", new Vector2(leftPanelX + 10, ly += 22), Color.LightSkyBlue);
                if (_playerShip.IsGotoActive && _playerShip.CurrentGotoTarget != null)
                    _spriteBatch.DrawString(_font, $"{(_playerShip.IsDockAssistActive ? "ROUTE" : "GOTO")}: {_playerShip.CurrentGotoTarget.Name}", new Vector2(leftPanelX + 10, ly += 22), _playerShip.IsDockAssistActive ? Color.LightSkyBlue : Color.Orange);
            }
        }

        private int DrawMountedWeaponIndicator(int leftPanelX, int leftPanelY)
        {
            if (_font == null)
            {
                return leftPanelY + 8;
            }

            int ly = leftPanelY + 8;
            bool hasMountedGun = !string.Equals(_mountedWeaponHudName, "None Mounted", StringComparison.OrdinalIgnoreCase);
            Color nameColor = hasMountedGun ? Color.Orange : Color.LightGray;
            _spriteBatch.DrawString(_font, $"Weapon: {_mountedWeaponHudName}", new Vector2(leftPanelX + 10, ly), nameColor);
            ly += 18;
            _spriteBatch.DrawString(_font, _mountedWeaponHudType, new Vector2(leftPanelX + 10, ly), hasMountedGun ? Color.Cyan : Color.White);
            ly += 18;

            if (!string.IsNullOrWhiteSpace(_mountedWeaponHudStats))
            {
                _spriteBatch.DrawString(_font, _mountedWeaponHudStats, new Vector2(leftPanelX + 10, ly), Color.White * 0.9f);
                ly += 18;
            }

            if (!string.IsNullOrWhiteSpace(_mountedWeaponHudFallback))
            {
                _spriteBatch.DrawString(_font, _mountedWeaponHudFallback, new Vector2(leftPanelX + 10, ly), Color.Yellow * 0.85f);
                ly += 18;
            }

            return ly;
        }

        private void DrawPoliceScanStatus(int leftPanelX, ref int ly)
        {
            if (_font == null || _policeScanSystem == null || string.IsNullOrWhiteSpace(_policeScanSystem.StatusText))
            {
                return;
            }

            Color statusColor = _policeScanSystem.State switch
            {
                PoliceScanState.Scanning => Color.LightSkyBlue,
                PoliceScanState.ContrabandDetected => Color.Orange,
                PoliceScanState.Cleared => Color.Lime,
                PoliceScanState.Enforcement => Color.OrangeRed,
                _ => Color.LightSkyBlue
            };

            _spriteBatch.DrawString(_font, _policeScanSystem.StatusText, new Vector2(leftPanelX + 10, ly += 18), statusColor);
        }

        private void DrawPoliceFugitiveStatus(int leftPanelX, ref int ly)
        {
            if (_font == null || _policeFugitiveManager == null || string.IsNullOrWhiteSpace(_policeFugitiveManager.StatusText))
                return;

            Color statusColor = _policeFugitiveManager.Heat == PoliceHeatLevel.HotPursuit
                ? Color.OrangeRed
                : _policeFugitiveManager.IsEvading
                    ? Color.Gold
                    : Color.Orange;
            _spriteBatch.DrawString(
                _font,
                _policeFugitiveManager.StatusText,
                new Vector2(leftPanelX + 10, ly += 18),
                statusColor);

            // Phase 78: contextual surrender prompt. Shown only while the
            // canonical fugitive authority is active (O(1) query); the full
            // eligibility check (Police presence, hostility, credits) runs on
            // the explicit S-key press, never per frame. The fee is derived
            // from the canonical current fugitive Heat.
            if (_policeFugitiveManager.IsActive)
            {
                int surrenderFee = PoliceFugitiveSurrenderService.GetSurrenderFee(_policeFugitiveManager.Heat);
                _spriteBatch.DrawString(
                    _font,
                    $"SURRENDER TO LIBERTY POLICE [Keys.S] — {surrenderFee:N0} CR",
                    new Vector2(leftPanelX + 10, ly += 18),
                    Color.LightGreen);
            }
        }

        /// <summary>
        /// Draw a Freelancer-style segmented bar (like the shield/hull/energy bars)
        /// </summary>
        private void DrawSegmentedBar(int x, int y, int totalWidth, int height, int segmentCount, int segmentGap, int segmentWidth, float fillPercent, Color fillColor, Color emptyColor) {
            for (int i = 0; i < segmentCount; i++) {
                int segX = x + i * (segmentWidth + segmentGap);
                float segmentThreshold = (float)(i + 1) / segmentCount;
                bool isFilled = fillPercent >= segmentThreshold;
                bool isPartial = !isFilled && fillPercent > (float)i / segmentCount;

                Rectangle segRect = new Rectangle(segX, y, segmentWidth, height);

                if (isFilled) {
                    _spriteBatch.Draw(_pixel, segRect, fillColor);
                    // Subtle highlight on top edge
                    _spriteBatch.Draw(_pixel, new Rectangle(segX, y, segmentWidth, 2), fillColor * 1.3f);
                } else if (isPartial) {
                    // Partially filled segment
                    float partialFill = (fillPercent - (float)i / segmentCount) * segmentCount;
                    int partialWidth = (int)(segmentWidth * partialFill);
                    _spriteBatch.Draw(_pixel, segRect, emptyColor);
                    _spriteBatch.Draw(_pixel, new Rectangle(segX, y, partialWidth, height), fillColor * 0.7f);
                } else {
                    _spriteBatch.Draw(_pixel, segRect, emptyColor);
                }
            }
        }

        private void DrawSpaceObjectBrackets() {
            if (_spaceObjects.Count == 0) return;
            for (int i = 0; i < _spaceObjects.Count; i++) {
                SpaceObject obj = _spaceObjects[i];
                Vector3 screenPos3D = GraphicsDevice.Viewport.Project(obj.Position, _camera.Projection, _camera.View, Matrix.Identity);
                if (screenPos3D.Z < 0 || screenPos3D.Z > 1) continue; // behind camera
                Vector2 screenPos = new Vector2(screenPos3D.X, screenPos3D.Y);
                float distance = Vector3.Distance(_playerShip.Position, obj.Position);
                float scale = MathHelper.Clamp(8000f / distance, 0.4f, 2.5f);
                DrawTargetBracket(screenPos, scale, i == _selectedSpaceObjectIndex);
                if (_font != null) {
                    _spriteBatch.DrawString(_font, obj.Name, screenPos + new Vector2(12, -20), i == _selectedSpaceObjectIndex ? Color.Orange : Color.LightBlue);
                    _spriteBatch.DrawString(_font, $"{distance / 1000f:F2}k", screenPos + new Vector2(12, 0), Color.LightGray);
                }
            }

            // Draw NPC ship hull bars and targeting crosshairs
            foreach (var npc in _npcShips) {
                if (npc.IsDestroyed) continue; // Don't draw hull bar for destroyed ships

                // Project ship position to screen
                Vector3 screenPos3D = GraphicsDevice.Viewport.Project(
                    npc.Position + new Vector3(0, 15, 0), // Offset above ship
                    _camera.Projection,
                    _camera.View,
                    Matrix.Identity
                );

                if (screenPos3D.Z < 0 || screenPos3D.Z > 1) continue; // Behind camera

                Vector2 screenPos = new Vector2(screenPos3D.X, screenPos3D.Y);
                float distance = Vector3.Distance(_playerShip.Position, npc.Position);

                // Only show hull bar for nearby ships (within 2000 units)
                if (distance > 2000f) continue;

                // Shield bar dimensions (above hull bar)
                int barWidth = 60;
                int barHeight = 6;
                float shieldPercent = npc.Shields?.ShieldPercentage ?? 0f;

                if (shieldPercent > 0f) {
                    // Draw shield bar above hull bar
                    Rectangle shieldBarBg = new Rectangle(
                        (int)(screenPos.X - barWidth / 2),
                        (int)screenPos.Y - barHeight - 2,
                        barWidth,
                        barHeight
                    );
                    Rectangle shieldBarFill = new Rectangle(
                        (int)(screenPos.X - barWidth / 2),
                        (int)screenPos.Y - barHeight - 2,
                        (int)(barWidth * shieldPercent),
                        barHeight
                    );
                    _spriteBatch.Draw(_pixel, shieldBarBg, Color.Black * 0.7f);
                    _spriteBatch.Draw(_pixel, shieldBarFill, new Color(80, 160, 255));
                    _spriteBatch.Draw(_pixel, new Rectangle(shieldBarBg.X, shieldBarBg.Y, shieldBarBg.Width, 1), Color.White * 0.3f);
                    _spriteBatch.Draw(_pixel, new Rectangle(shieldBarBg.X, shieldBarBg.Bottom - 1, shieldBarBg.Width, 1), Color.White * 0.3f);
                }

                // Hull bar dimensions
                float hullPercent = npc.Hull.HullPercentage;
                Color hullColor = npc.Hull.GetHullColor();

                // Center the bar on screen position
                Rectangle barBg = new Rectangle(
                    (int)(screenPos.X - barWidth / 2),
                    (int)screenPos.Y,
                    barWidth,
                    barHeight
                );
                Rectangle barFill = new Rectangle(
                    (int)(screenPos.X - barWidth / 2),
                    (int)screenPos.Y,
                    (int)(barWidth * hullPercent),
                    barHeight
                );

                // Draw background (dark)
                _spriteBatch.Draw(_pixel, barBg, Color.Black * 0.7f);
                // Draw fill (health color)
                _spriteBatch.Draw(_pixel, barFill, hullColor);
                // Draw border
                _spriteBatch.Draw(_pixel, new Rectangle(barBg.X, barBg.Y, barBg.Width, 1), Color.White * 0.5f);
                _spriteBatch.Draw(_pixel, new Rectangle(barBg.X, barBg.Bottom - 1, barBg.Width, 1), Color.White * 0.5f);
                _spriteBatch.Draw(_pixel, new Rectangle(barBg.X, barBg.Y, 1, barBg.Height), Color.White * 0.5f);
                _spriteBatch.Draw(_pixel, new Rectangle(barBg.Right - 1, barBg.Y, 1, barBg.Height), Color.White * 0.5f);

                // Optional: Draw ship name below bar if close enough
                if (_font != null && distance < 1000f) {
                    Vector2 nameSize = _font.MeasureString(npc.Name);
                    _spriteBatch.DrawString(_font, npc.Name,
                        new Vector2(screenPos.X - nameSize.X / 2, screenPos.Y + barHeight + 2),
                        Color.White * 0.8f);
                }

                // Only draw lead indicator for hostile targets
                if (_reputationManager == null || _reputationManager.IsFactionCurrentlyHostile(npc.FactionId)) {
                    DrawLeadingCrosshair(npc);
                }
            }
        }

        private void DrawTargetBracket(Vector2 center, float scale, bool selected) {
            int lineLen = (int)(20 * scale);
            int thickness = 2;
            Color col = selected ? Color.Orange : Color.LightBlue;
            // Corners
            // Top-left
            _spriteBatch.Draw(_pixel, new Rectangle((int)(center.X - lineLen), (int)(center.Y - lineLen), lineLen, thickness), col);
            _spriteBatch.Draw(_pixel, new Rectangle((int)(center.X - lineLen), (int)(center.Y - lineLen), thickness, lineLen), col);
            // Top-right
            _spriteBatch.Draw(_pixel, new Rectangle((int)(center.X), (int)(center.Y - lineLen), lineLen, thickness), col);
            _spriteBatch.Draw(_pixel, new Rectangle((int)(center.X + lineLen - thickness), (int)(center.Y - lineLen), thickness, lineLen), col);
            // Bottom-left
            _spriteBatch.Draw(_pixel, new Rectangle((int)(center.X - lineLen), (int)(center.Y), lineLen, thickness), col);
            _spriteBatch.Draw(_pixel, new Rectangle((int)(center.X - lineLen), (int)(center.Y + lineLen - thickness), thickness, lineLen), col);
            // Bottom-right
            _spriteBatch.Draw(_pixel, new Rectangle((int)(center.X), (int)(center.Y), lineLen, thickness), col);
            _spriteBatch.Draw(_pixel, new Rectangle((int)(center.X + lineLen - thickness), (int)(center.Y), thickness, lineLen), col);
        }

        private void DrawGotoStatus() {
            if (_font == null)
            {
                return;
            }

            if (_playerShip.IsDockAssistActive && _playerShip.CurrentDockAssistTarget != null)
            {
                if (!DockNavigation.TryBuildDockAssistHudData(_playerShip.CurrentDockAssistTarget, _playerShip.Position, true, out DockAssistHudData dockHud, out _))
                {
                    return;
                }

                List<string> lines = new List<string>
                {
                    dockHud.StationLabel,
                    dockHud.DistanceLabel,
                    dockHud.DockRangeLabel
                };

                if (!string.IsNullOrWhiteSpace(dockHud.RangeDeltaLabel))
                {
                    lines.Add(dockHud.RangeDeltaLabel);
                }

                if (!string.IsNullOrWhiteSpace(dockHud.GuidanceLabel))
                {
                    lines.Add(dockHud.GuidanceLabel);
                }

                float panelWidth = 0f;
                float panelHeight = 0f;
                foreach (string line in lines)
                {
                    Vector2 size = _font.MeasureString(line);
                    panelWidth = Math.Max(panelWidth, size.X);
                    panelHeight += size.Y + 2f;
                }

                panelWidth += 28f;
                panelHeight += 16f;

                Vector2 pos = new Vector2(GraphicsDevice.Viewport.Width / 2 - panelWidth / 2f, 30);
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 10, (int)pos.Y - 10, (int)panelWidth, (int)panelHeight), Color.Black * 0.5f);

                Vector2 cursor = pos;
                _spriteBatch.DrawString(_font, dockHud.StationLabel, cursor, Color.LightSkyBlue);
                cursor.Y += _font.MeasureString(dockHud.StationLabel).Y + 2f;
                _spriteBatch.DrawString(_font, dockHud.DistanceLabel, cursor, Color.White);
                cursor.Y += _font.MeasureString(dockHud.DistanceLabel).Y + 2f;
                _spriteBatch.DrawString(_font, dockHud.DockRangeLabel, cursor, Color.White);
                cursor.Y += _font.MeasureString(dockHud.DockRangeLabel).Y + 2f;

                if (!string.IsNullOrWhiteSpace(dockHud.RangeDeltaLabel))
                {
                    _spriteBatch.DrawString(_font, dockHud.RangeDeltaLabel, cursor, Color.White);
                    cursor.Y += _font.MeasureString(dockHud.RangeDeltaLabel).Y + 2f;
                }

                if (!string.IsNullOrWhiteSpace(dockHud.GuidanceLabel))
                {
                    _spriteBatch.DrawString(_font, dockHud.GuidanceLabel, cursor, dockHud.InRange ? Color.Lime : Color.Orange);
                }
                return;
            }

            if (_playerShip.IsGotoActive && _playerShip.CurrentGotoTarget != null)
            {
                Vector2 pos = new Vector2(GraphicsDevice.Viewport.Width / 2 -  120, 30);
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 10, (int)pos.Y - 10, 250, 50), Color.Black * 0.4f);
                float dist = Vector3.Distance(_playerShip.Position, _playerShip.CurrentGotoTarget.Position) - _playerShip.CurrentGotoTarget.Radius;
                _spriteBatch.DrawString(_font, $"GOTO: {_playerShip.CurrentGotoTarget.Name}", pos, Color.Orange);
                string routeLabel = _playerShip.GotoAutopilot != null ? _playerShip.GotoAutopilot.CurrentNodeDescription : "Legacy";
                _spriteBatch.DrawString(_font, $"ROUTE: {routeLabel}", pos + new Vector2(0, 22), Color.White);
                _spriteBatch.DrawString(_font, $"DIST: {Math.Max(dist, 0) / 1000f:F2} k", pos + new Vector2(0, 44), Color.White);
            }
        }

        private void DrawSunDistanceIndicator() {
            // Calculate distance to sun
            float sunDistance = _sun.GetDistance(_playerShip.Position);
            float sunDistanceKm = sunDistance / 1000f;

            // Draw sun distance panel (top-right) - MADE BIGGER
            Rectangle panel = new Rectangle(GraphicsDevice.Viewport.Width - 320, 10, 310, 180);
            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.8f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 3), Color.Orange);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, 3, panel.Height), Color.Orange);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X + panel.Width - 3, panel.Y, 3, panel.Height), Color.Orange);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y + panel.Height - 3, panel.Width, 3), Color.Orange);

            // Draw title bar with "SUN" label using bars
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X + 5, panel.Y + 5, panel.Width - 10, 40), Color.Orange * 0.4f);

            // Distance bar visualization (8km = full bar, 0km = empty) - MADE TALLER
            float maxDistance = 8000f; // Max distance to show (8km)
            float distanceRatio = MathHelper.Clamp(1f - (sunDistance / maxDistance), 0f, 1f);
            int barWidth = (int)((panel.Width - 20) * distanceRatio);

            // Color changes as you get closer: Blue -> Yellow -> Orange -> Red
            Color distanceColor;
            if (distanceRatio < 0.25f) distanceColor = Color.Cyan; // Far
            else if (distanceRatio < 0.5f) distanceColor = Color.Yellow; // Medium
            else if (distanceRatio < 0.75f) distanceColor = Color.Orange; // Close
            else distanceColor = Color.Red; // Very close!

            // Background bar - MUCH TALLER
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X + 10, panel.Y + 50, panel.Width - 20, 60), Color.DarkGray * 0.5f);
            // Distance bar (fills as you get closer)
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X + 10, panel.Y + 50, barWidth, 60), distanceColor * 0.9f);

            // Numeric display using stacked bars (like 7-segment display)
            DrawNumericDistance(panel.X + 15, panel.Y + 115, sunDistanceKm);
        }

        private void DrawNumericDistance(int x, int y, float distanceKm) {
            // Simple bar-based numeric display
            // Shows distance in kilometers with 2 digits
            int distance = (int)distanceKm;
            int thousands = (distance / 1000) % 10;
            int hundreds = (distance / 100) % 10;
            int tens = (distance / 10) % 10;
            int ones = distance % 10;

            // Draw simplified digit bars
            int digitWidth = 50;
            int spacing = 10;

            if (thousands > 0) {
                DrawSimpleDigit(x, y, thousands);
                x += digitWidth + spacing;
            }
            if (thousands > 0 || hundreds > 0) {
                DrawSimpleDigit(x, y, hundreds);
                x += digitWidth + spacing;
            }
            DrawSimpleDigit(x, y, tens);
            x += digitWidth + spacing;
            DrawSimpleDigit(x, y, ones);
        }

        private void DrawSimpleDigit(int x, int y, int digit) {
            // Draw a simple bar representation of the digit
            int barHeight = 5;

            Color digitColor = Color.Cyan;

            // Just draw a vertical bar with height representing the digit (0-9)
            // Each unit adds one segment
            int totalHeight = digit * barHeight;
            _spriteBatch.Draw(_pixel, new Rectangle(x, y + (9 - digit) * barHeight, 40, totalHeight), digitColor);

            // Draw outline
            _spriteBatch.Draw(_pixel, new Rectangle(x, y, 40, 2), digitColor * 0.5f);
            _spriteBatch.Draw(_pixel, new Rectangle(x, y + 45, 40, 2), digitColor * 0.5f);
            _spriteBatch.Draw(_pixel, new Rectangle(x, y, 2, 45), digitColor * 0.5f);
            _spriteBatch.Draw(_pixel, new Rectangle(x + 38, y, 2, 45), digitColor * 0.5f);
        }

        /// <summary>
        /// Draw a leading crosshair showing where to shoot to hit a moving target
        /// </summary>
        private void DrawLeadingCrosshair(NpcShip target) {
            // Calculate where the target will be when our bullet arrives
            float distance = Vector3.Distance(_playerShip.Position, target.Position);

            // Get weapon speed (use current weapon's speed)
            float projectileSpeed = 1200f; // Default speed
            var weaponStats = _weaponSystem.GetCurrentWeaponStats();
            if (weaponStats != null) {
                projectileSpeed = weaponStats.Speed;
            }

            // Don't draw lead indicator for beams or instant-hit weapons
            if (projectileSpeed <= 0f) {
                return;
            }

            // Time for bullet to reach target
            float timeToHit = distance / projectileSpeed;

            // Predict target position
            Vector3 predictedPosition = target.Position + target.Velocity * timeToHit;

            // Project predicted position to screen
            Vector3 leadScreenPos3D = GraphicsDevice.Viewport.Project(
                predictedPosition,
                _camera.Projection,
                _camera.View,
                Matrix.Identity
            );

            if (leadScreenPos3D.Z < 0 || leadScreenPos3D.Z > 1) return; // Behind camera

            Vector2 leadScreenPos = new Vector2(leadScreenPos3D.X, leadScreenPos3D.Y);

            // Check if on screen
            if (leadScreenPos.X < 0 || leadScreenPos.X > GraphicsDevice.Viewport.Width ||
                leadScreenPos.Y < 0 || leadScreenPos.Y > GraphicsDevice.Viewport.Height)
                return;

            // Draw leading crosshair
            Color leadColor = Color.Red * 0.8f; // Red crosshair for aiming
            int size = 15;
            int thickness = 2;
            int gap = 5;

            // Horizontal lines
            _spriteBatch.Draw(_pixel,
                new Rectangle((int)leadScreenPos.X - size, (int)leadScreenPos.Y - thickness / 2, size - gap, thickness),
                leadColor);
            _spriteBatch.Draw(_pixel,
                new Rectangle((int)leadScreenPos.X + gap, (int)leadScreenPos.Y - thickness / 2, size - gap, thickness),
                leadColor);

            // Vertical lines
            _spriteBatch.Draw(_pixel,
                new Rectangle((int)leadScreenPos.X - thickness / 2, (int)leadScreenPos.Y - size, thickness, size - 10),
                leadColor);
            _spriteBatch.Draw(_pixel,
                new Rectangle((int)leadScreenPos.X - thickness / 2, (int)leadScreenPos.Y + 10, thickness, size - 10),
                leadColor);

            // Center dot
            _spriteBatch.Draw(_pixel,
                new Rectangle((int)leadScreenPos.X - 2, (int)leadScreenPos.Y - 2, 4, 4),
                leadColor);

            // Optional: Draw a line from current position to lead position
            float lineDistance = Vector2.Distance(new Vector2(leadScreenPos3D.X, leadScreenPos3D.Y),
                new Vector2(GraphicsDevice.Viewport.Project(target.Position, _camera.Projection, _camera.View, Matrix.Identity).X,
                           GraphicsDevice.Viewport.Project(target.Position, _camera.Projection, _camera.View, Matrix.Identity).Y));

            if (lineDistance > 5f) // Only draw line if lead is far enough from actual position
            {
                Vector3 actualScreenPos3D = GraphicsDevice.Viewport.Project(target.Position, _camera.Projection, _camera.View, Matrix.Identity);
                Vector2 actualScreenPos = new Vector2(actualScreenPos3D.X, actualScreenPos3D.Y);
                DrawLine(actualScreenPos, leadScreenPos, 1, leadColor * 0.4f);
            }
        }

        /// <summary>
        /// Handle undocking from station
        /// </summary>
        private void HandleUndock() {
            _playerTargetScan?.Reset();
            _policeScanSystem?.Reset();
            _policeContrabandStopCoordinator?.Reset();
            if (_stationSession?.IsRealDockedSession == true)
            {
                LaunchFromStationSession();
                return;
            }

            _notificationManager?.ShowMessage("Undocked - Systems online", 2f);
            MarkFirstDockHintCompleted();
            _playerShip.Reset();
            _playerShip.EnginesKilled = false;
            IsMouseVisible = !_playerShip.IsFreeFlightMode;
        }

        private void BoardPlayerShip()
        {
            if (_stationSession?.IsRealDockedSession != true || _stationTransitioning)
            {
                return;
            }

            BeginStationLaunch("Boarded player ship");
        }

        private void BeginStationLaunch(string reason)
        {
            if (_stationTransitioning || _stationSession?.IsRealDockedSession != true)
            {
                return;
            }

            _stationTransitioning = true;
            Console.WriteLine($"[STATION] {reason}; beginning station cleanup and launch.");
            _notificationManager?.ShowMessage(reason, 1.5f);

            // StationDockUI owns the existing docked-state teardown. Its event
            // synchronously reaches HandleUndock, which calls the same launch
            // method whether this was boarding or an emergency developer exit.
            if (_stationDockUI?.IsDocked == true)
            {
                _stationDockUI.Undock();
            }
            else
            {
                LaunchFromStationSession();
            }
        }

        private void LaunchFromStationSession()
        {
            StationSession session = _stationSession;
            _stationTestMode = false;
            _stationEntryKeyHeld = false;
            _stationEscapeKeyHeld = false;
            _stationInteractionKeyHeld = false;
            _stationShipDealerUI?.Close();
            _stationEquipmentDealerUI?.Close();
            _stationCommodityTraderUI?.Close();
            _stationMissionBoardUI?.Close();
            _stationInteractions.Clear();
            _stationBribeOffer = null;
            _stationBribeNpc = null;
            _stationDialogueText = string.Empty;
            _stationDialogueRemaining = 0.0f;

            if (session?.PlayerShip != null)
            {
                // This is the intentional handoff from local station display
                // coordinates back to the authoritative spaceflight transform.
                session.PlayerShip.RestoreFlightState(session.LaunchPosition, session.LaunchForward);
                Console.WriteLine($"[STATION] Launch restored {_playerShip.DisplayName} at {session.LaunchPosition} facing {session.LaunchForward}; station={session.StationDisplayName} system={session.SystemIndex}");
            }

            _stationSession = null;
            _stationTransitioning = false;
            IsMouseVisible = !_playerShip.IsFreeFlightMode;
            Window.Title = "Roguelancer";
            _camera?.Follow(_playerShip.Position, _playerShip.Forward, _playerShip.Up, 1.0f);
            _notificationManager?.ShowMessage("Launched - Systems online", 2f);
            Console.WriteLine("[STATION] Returned to normal spaceflight from docked station session.");
            PlotTradePlanNavigation(showNotification: false);
        }

        /// <summary>
        /// Handle ship purchase event
        /// </summary>
        private void HandleShipPurchased(ShipDefinition newShip) {
            Console.WriteLine($"[SHIP PURCHASE] Switched to {newShip.Name}");
            _notificationManager?.ShowMessage($"Ship purchased: {newShip.Name}!", 3f);

            // The on-foot bay renders the authoritative Ship instance directly;
            // refresh its model-derived service envelope and boarding prompt in
            // the same frame as the transaction.
            _stationTestScene?.RefreshParkedShip(_playerShip);
            if (_stationTestMode)
            {
                BuildStationInteractions();
            }

            // Re-register hull event handlers (they get reset when SetHull is called)
            _playerShip.Hull.OnDestroyed += () => {
                Console.WriteLine("💀 PLAYER SHIP DESTROYED!");
                _notificationManager?.ShowMessage("SHIP DESTROYED", 5f);
                _explosionParticles?.TriggerExplosion(_playerShip.Position, _playerShip.Velocity, intensity: 1.5f);
            };

            // Re-connect notification manager and explosion systems
            _playerShip.SetNotificationManager(_notificationManager);
            _playerShip.SetExplosionSystem(_explosionParticles);
            _playerShip.SetDamageSmokeSystem(_damageSmokeParticles);
            _weaponSystem?.SetWeaponEnergySystem(_playerShip.WeaponEnergy);

            Console.WriteLine($"[SHIP PURCHASE] New ship fully configured with hull: {_playerShip.Hull.MaxHull}, energy: {_playerShip.Energy.MaxEnergy}, shields: {_playerShip.Shields?.MaxShields ?? 0}");
        }

        /// <summary>
        /// Handle window activation
        /// </summary>
        private void OnWindowActivated(object sender, EventArgs e) {
            _isWindowFocused = true;
            _prevKeys = Keyboard.GetState();
            _prevMouseState = Mouse.GetState();
            _inputCooldown = InputCooldownTime;
            Console.WriteLine("[WINDOW] ACTIVATED - Input enabled, cooldown started.");
        }

        /// <summary>
        /// Handle window deactivation
        /// </summary>
        private void OnWindowDeactivated(object sender, EventArgs e) {
            _isWindowFocused = false;
            // The on-foot prototype is an isolated view over the existing
            // ship state; losing focus must not reset flight while testing it.
            if (!_stationTestMode) _playerShip.Reset();
            Console.WriteLine(_stationTestMode
                ? "[WINDOW] DEACTIVATED - Station test paused; flight state preserved."
                : "[WINDOW] DEACTIVATED - Input disabled, ship state reset.");
        }

        /// <summary>
        /// Handle window focus changes
        /// </summary>
        private void OnWindowFocusChanged(object sender, EventArgs e) {
            _isWindowFocused = IsActive;
        }

        private void EnterStationTestMode(KeyboardState keyboardState)
        {
            if (_stationDockUI?.IsDocked == true || _systemMap?.IsVisible == true || _jumpHoleManager?.IsInTransit == true) {
                _notificationManager?.ShowMessage("Exit the current overlay/dock UI before station test", 2f);
                return;
            }

            StationSession session = StationSession.CreateDeveloperTest(_playerShip);
            if (!EnterStationSession(session, keyboardState)) return;

            _notificationManager?.ShowMessage("Station test entered | F10 or Esc to return to flight", 3f);
            Console.WriteLine("[STATION TEST] Entered developer station bay session");
        }

        private bool EnterStationSession(StationSession session, KeyboardState keyboardState)
        {
            if (session == null || _stationTestScene == null || _stationCharacterCamera == null)
            {
                _notificationManager?.ShowMessage("Station interior is not ready; ship state preserved", 3f);
                Console.WriteLine("[STATION] Cannot enter: scene or camera is unavailable.");
                return false;
            }

            if (session.IsRealDockedSession)
            {
                FactionAccessResult dockingAccess = FactionAccessService.EvaluateDocking(
                    _reputationManager,
                    session.DockedStation?.FactionId,
                    session.DockedStation?.Name);
                if (!dockingAccess.IsAllowed)
                {
                    _notificationManager?.ShowMessage(dockingAccess.FailureMessage, 3f);
                    Console.WriteLine($"[STATION] Real station entry rejected: {dockingAccess.FailureMessage}");
                    return false;
                }
            }

            if (!EnsureStationCharacterLoaded()) return false;

            _stationSession = session;
            _stationTestScene.ResetSession();
            _stationTestScene.RefreshParkedShip(_playerShip);
            _stationPlayerCharacter.ResetToSpawn();
            foreach (StationNpc npc in _stationNpcs) npc.Reset();
            _stationDialogueText = string.Empty;
            _stationDialogueRemaining = 0.0f;
            _stationBribeOffer = null;
            _stationBribeNpc = null;
            _stationCharacterCamera.Reset(_stationPlayerCharacter.Position, _stationPlayerCharacter.YawDegrees);
            BuildStationInteractions();
            _performanceDiagnostics.LogGraphicsConfiguration(this, _graphics, "station-entry");

            // Gate transition-sensitive keys until their current physical state
            // has been released. This prevents docking/F10/E held across a mode
            // boundary from triggering an immediate action.
            _stationEntryKeyHeld = keyboardState.IsKeyDown(Keys.F10);
            _stationEscapeKeyHeld = keyboardState.IsKeyDown(Keys.Escape);
            _stationInteractionKeyHeld = keyboardState.IsKeyDown(Keys.E);
            _stationTestMode = true;
            _performanceDiagnostics.SetMode(stationMode: true);
            IsMouseVisible = false;
            Window.Title = session.IsRealDockedSession
                ? $"Roguelancer - {session.StationDisplayName}"
                : "Roguelancer - Station Test Bay";
            Console.WriteLine(session.IsRealDockedSession
                ? $"[STATION] Entered real docked session at {session.StationDisplayName}"
                : "[STATION TEST] Entered developer station bay session");
            return true;
        }

        private void BuildStationInteractions()
        {
            _stationInteractions.Clear();
            if (_stationSession == null || _stationTestScene == null) return;

            if (_stationSession.IsRealDockedSession)
            {
                Vector3 boardingPoint = _stationTestScene.GetBoardingPoint(_playerShip);
                _stationInteractions.Add(new StationInteraction(
                    "board-player-ship",
                    boardingPoint,
                    2.6f,
                    _playerShip?.DisplayName ?? "PLAYER SHIP",
                    "Press E to board ship",
                    BoardPlayerShip));
            }

            if (!_stationTestScene.IsAirlockOpen)
            {
                _stationInteractions.Add(new StationInteraction(
                    "station-airlock",
                    _stationTestScene.AirlockInteractionPosition,
                    2.5f,
                    "STATION INTERIOR",
                    _stationTestScene.AirlockActionLabel,
                    OpenStationAirlock));
            }

            _stationInteractions.Add(new StationInteraction(
                "station-equipment",
                _stationTestScene.EquipmentInteractionPosition,
                2.0f,
                "EQUIPMENT",
                "Press E to browse",
                OpenEquipmentDealer));
            _stationInteractions.Add(new StationInteraction(
                "commodity-trader",
                _stationTestScene.CommodityTraderInteractionPosition,
                2.0f,
                _stationTestScene.CommodityTraderSignText,
                "Press E to trade",
                OpenCommodityTrader));
            if (_stationTestScene.IsBarDoorOpen)
            {
                _stationInteractions.Add(new StationInteraction(
                    "mission-board",
                    _stationTestScene.MissionBoardInteractionPosition,
                    2.2f,
                    _stationTestScene.MissionBoardSignText,
                    "Press E to browse jobs",
                    OpenMissionBoard));
            }
            if (!_stationTestScene.IsBarDoorOpen)
            {
                _stationInteractions.Add(new StationInteraction(
                    "station-bar-door",
                    _stationTestScene.BarInteractionPosition,
                    2.0f,
                    "BAR",
                    _stationTestScene.BarDoorActionLabel,
                    OpenStationBarDoor));
            }

            foreach (StationNpc npc in _stationNpcs)
            {
                if (!npc.IsInteractive) continue;
                bool isShipDealer = string.Equals(npc.Id, "ship-dealer", StringComparison.OrdinalIgnoreCase);
                _stationInteractions.Add(new StationInteraction(
                    $"npc-{npc.Id}",
                    npc.Position,
                    npc.InteractionRadius,
                    npc.InteractionLabel,
                    "Press E to talk",
                    isShipDealer ? () => OpenShipDealer(npc) : () => TalkToStationNpc(npc)));
            }
        }

        private StationInteraction GetActiveStationInteraction()
        {
            if (_stationPlayerCharacter == null) return null;
            return StationInteractionResolver.FindNearest(
                _stationInteractions,
                _stationPlayerCharacter.Position,
                _stationPlayerCharacter.LogicalForward);
        }

        private void OpenStationAirlock()
        {
            if (_stationTestScene?.TryOpenAirlock() != true) return;
            BuildStationInteractions();
            _notificationManager?.ShowMessage("Airlock opening", 1.25f);
        }

        private void OpenStationBarDoor()
        {
            if (_stationTestScene?.TryOpenBarDoor() != true) return;
            BuildStationInteractions();
            _notificationManager?.ShowMessage("Bar door opening", 1.25f);
        }

        private void TalkToStationNpc(StationNpc npc)
        {
            if (_stationPlayerCharacter == null || npc == null) return;
            npc.FacePlayer(_stationPlayerCharacter.Position);
            _stationBribeOffer = null;
            _stationBribeNpc = null;
            string line = npc.Dialogue.Text;
            if (string.Equals(npc.Id, "bartender", StringComparison.OrdinalIgnoreCase))
            {
                line = StationBarSocial.GetBartenderMissionLine(
                    _missionManager?.ActiveMission ?? _missionManager?.UnclaimedCompletedMission);
            }
            else if (string.Equals(npc.Id, "smuggler", StringComparison.OrdinalIgnoreCase) &&
                     _missionManager?.ActiveMission == null)
            {
                line = "Plenty of people around here pay for problems to disappear.";
            }

            string policeAmbient = PoliceAttentionPresentation.GetStationAmbientLine(
                _stationSession?.DockedStation?.FactionId,
                _reputationManager);
            if (!string.IsNullOrEmpty(policeAmbient))
                line = string.IsNullOrEmpty(line) ? policeAmbient : $"{line} {policeAmbient}";

            BarNpc reputationContact = StationBarSocial.GetReputationContactProfile(npc.Id);
            FactionBribeOffer bribeOffer = FactionBribeService.GetOfferForContact(
                reputationContact,
                _stationSession?.DockedStation?.FactionId,
                _reputationManager,
                _playerCredits);
            if (bribeOffer != null)
            {
                line = $"{line} {bribeOffer.BuildDialogueLine()}";
                if (bribeOffer.IsValid)
                {
                    _stationBribeOffer = bribeOffer;
                    _stationBribeNpc = npc;
                }
            }

            _stationDialogueText = $"{npc.Dialogue.Speaker}: {line}";
            _stationDialogueRemaining = npc.Dialogue.Duration;
        }

        private void OpenShipDealer(StationNpc npc)
        {
            if (_stationShipDealerUI == null || _stationPlayerCharacter == null || _stationSession == null)
            {
                _notificationManager?.ShowMessage("Ship dealer is unavailable", 2f);
                return;
            }

            _shipDealer?.SetDockedStation(_stationSession.DockedStation);
            if (_shipDealer != null && !_shipDealer.CanUseService(out string serviceMessage))
            {
                _notificationManager?.ShowMessage(serviceMessage, 3f);
                _stationDialogueText = $"Ship Dealer: {serviceMessage}";
                _stationDialogueRemaining = 3.5f;
                return;
            }

            npc?.FacePlayer(_stationPlayerCharacter.Position);
            _stationShipDealerUI.Open(_stationSession.StationDisplayName, _playerCredits, _playerShip);
            _stationDialogueText = string.Empty;
            _stationDialogueRemaining = 0f;
        }

        private void OpenEquipmentDealer()
        {
            if (_stationEquipmentDealerUI == null || _stationPlayerCharacter == null || _stationSession == null)
            {
                _notificationManager?.ShowMessage("Equipment terminal is unavailable", 2f);
                return;
            }

            _equipmentDealer?.SetDockedStation(_stationSession.DockedStation);
            if (_equipmentDealer != null && !_equipmentDealer.CanUseService(out string serviceMessage))
            {
                _notificationManager?.ShowMessage(serviceMessage, 3f);
                _stationDialogueText = $"Equipment Dealer: {serviceMessage}";
                _stationDialogueRemaining = 3.5f;
                return;
            }

            _stationEquipmentDealerUI.Open(_stationSession.StationDisplayName, _playerCredits, _playerShip);
            _stationDialogueText = string.Empty;
            _stationDialogueRemaining = 0f;
        }

        private void OpenCommodityTrader()
        {
            if (_stationCommodityTraderUI == null || _stationPlayerCharacter == null || _stationSession == null)
            {
                _notificationManager?.ShowMessage("Commodity Trader is unavailable", 2f);
                return;
            }

            if (_stationSession.DockedStation == null)
            {
                _notificationManager?.ShowMessage("Commodity Trader requires a real docked station", 2f);
                return;
            }

            _stationCommodityTraderUI.Open(
                _stationSession.StationDisplayName,
                _stationSession.DockedStation,
                _playerCredits,
                _playerShip);
            _stationDialogueText = string.Empty;
            _stationDialogueRemaining = 0f;
        }

        private void OpenMissionBoard()
        {
            if (_stationMissionBoardUI == null || _stationPlayerCharacter == null || _stationSession == null)
            {
                _notificationManager?.ShowMessage("Mission board is unavailable", 2f);
                return;
            }

            _stationMissionBoardUI.Open(_stationSession.StationDisplayName, _stationSession.DockedStation);
            _stationDialogueText = string.Empty;
            _stationDialogueRemaining = 0f;
        }

        private void ExitStationTestMode()
        {
            if (_stationSession?.IsRealDockedSession == true)
            {
                BeginStationLaunch("Emergency developer exit from docked station");
                return;
            }

            _stationTestMode = false;
            _performanceDiagnostics.SetMode(stationMode: false);
            _stationEntryKeyHeld = false;
            _stationEscapeKeyHeld = false;
            _stationInteractionKeyHeld = false;
            _stationShipDealerUI?.Close();
            _stationEquipmentDealerUI?.Close();
            _stationCommodityTraderUI?.Close();
            _stationMissionBoardUI?.Close();
            _stationInteractions.Clear();
            _stationDialogueText = string.Empty;
            _stationDialogueRemaining = 0.0f;
            _stationSession = null;
            IsMouseVisible = !_playerShip.IsFreeFlightMode;
            Window.Title = "Roguelancer";
            _camera?.Follow(_playerShip.Position, _playerShip.Forward, _playerShip.Up, 1.0f);
            _notificationManager?.ShowMessage("Returned to normal space flight", 2f);
            Console.WriteLine("[STATION TEST] Returned to normal space flight");
        }

        private void UpdateStationTestMode(GameTime gameTime, KeyboardState keyboardState, MouseState mouseState)
        {
            float deltaTime = Math.Clamp((float)gameTime.ElapsedGameTime.TotalSeconds, 0.0f, 0.1f);
            _notificationManager?.Update(gameTime);
            _stationShipDealerUI?.Update(deltaTime);
            _stationEquipmentDealerUI?.Update(deltaTime);
            _stationCommodityTraderUI?.Update(deltaTime);
            _stationMissionBoardUI?.Update(deltaTime);
            if (_stationDialogueRemaining > 0.0f)
            {
                _stationDialogueRemaining = MathF.Max(0.0f, _stationDialogueRemaining - deltaTime);
                if (_stationDialogueRemaining <= 0.0f) _stationDialogueText = string.Empty;
            }
            if (_stationEntryKeyHeld && keyboardState.IsKeyUp(Keys.F10)) _stationEntryKeyHeld = false;
            if (_stationEscapeKeyHeld && keyboardState.IsKeyUp(Keys.Escape)) _stationEscapeKeyHeld = false;
            if (_stationInteractionKeyHeld && keyboardState.IsKeyUp(Keys.E)) _stationInteractionKeyHeld = false;
            bool f10ExitPressed = !_stationEntryKeyHeld && keyboardState.IsKeyDown(Keys.F10) && _prevKeys.IsKeyUp(Keys.F10);
            bool escapeExitPressed = !_stationEscapeKeyHeld && keyboardState.IsKeyDown(Keys.Escape) && _prevKeys.IsKeyUp(Keys.Escape);
            if (f10ExitPressed) {
                ExitStationTestMode();
                return;
            }

            if (_stationPlayerCharacter == null || _stationCharacterCamera == null) return;

            if (_stationBribeOffer != null)
            {
                if (escapeExitPressed)
                {
                    _stationDialogueText = $"{_stationBribeNpc?.DisplayName ?? "Contact"}: No deal. I will keep the connection quiet.";
                    _stationDialogueRemaining = 3.5f;
                    _stationBribeOffer = null;
                    _stationBribeNpc = null;
                    return;
                }

                if (keyboardState.IsKeyDown(Keys.Enter) && _prevKeys.IsKeyUp(Keys.Enter))
                {
                    if (FactionBribeService.TryPurchase(
                        _stationBribeOffer,
                        _reputationManager,
                        _playerCredits,
                        out ReputationChangeResult reputationChange,
                        out string failureReason))
                    {
                        _stationDialogueText = $"{_stationBribeNpc?.DisplayName ?? "Contact"}: Done. {reputationChange.FactionDisplayName} now has you at {ReputationManager.FormatStanding(reputationChange.NewValue)}.";
                        _notificationManager?.ShowMessage($"Paid {_stationBribeOffer.CreditCost:N0} credits to a faction contact.", 3f);
                    }
                    else
                    {
                        _stationDialogueText = $"{_stationBribeNpc?.DisplayName ?? "Contact"}: No deal — {failureReason}.";
                    }
                    _stationDialogueRemaining = 3.5f;
                    _stationBribeOffer = null;
                    _stationBribeNpc = null;
                    return;
                }

                IsMouseVisible = false;
                return;
            }

            // The dealer overlay keeps the station visible and NPC animation
            // alive, but consumes movement and service input until it closes.
            // Escape is handled by the overlay before it can become the
            // emergency-launch shortcut below.
            if (_stationShipDealerUI?.IsOpen == true ||
                _stationEquipmentDealerUI?.IsOpen == true ||
                _stationCommodityTraderUI?.IsOpen == true ||
                _stationMissionBoardUI?.IsOpen == true)
            {
                _stationTestScene?.Update(deltaTime);
                foreach (StationNpc npc in _stationNpcs) npc.Update(deltaTime);
                _stationCharacterCamera.Update(_stationPlayerCharacter.Position, deltaTime, recenterMouse: true, _stationTestScene, _performanceDiagnostics);
                if (_stationShipDealerUI?.IsOpen == true)
                {
                    _stationShipDealerUI.HandleInput(keyboardState, _prevKeys);
                }
                else if (_stationEquipmentDealerUI?.IsOpen == true)
                {
                    _stationEquipmentDealerUI?.HandleInput(keyboardState, _prevKeys);
                }
                else if (_stationCommodityTraderUI?.IsOpen == true)
                {
                    _stationCommodityTraderUI?.HandleInput(keyboardState, _prevKeys);
                }
                else
                {
                    _stationMissionBoardUI?.HandleInput(keyboardState, _prevKeys);
                }
                IsMouseVisible = false;
                return;
            }

            if (escapeExitPressed) {
                ExitStationTestMode();
                return;
            }

            // The explicit validation mode keeps the normal on-foot
            // interaction path intact while providing the requested M-key
            // entry point to the real Market Opportunities UI. Normal station
            // sessions still require the physical mission-board interaction.
            if (_devTradeRouteValidation && keyboardState.IsKeyDown(Keys.M) && _prevKeys.IsKeyUp(Keys.M))
            {
                OpenMissionBoard();
                return;
            }

            _stationTestScene?.Update(deltaTime);
            if (keyboardState.IsKeyDown(Keys.F12) && _prevKeys.IsKeyUp(Keys.F12)) {
                _stationPlayerCharacter.CapsuleDebugVisible = !_stationPlayerCharacter.CapsuleDebugVisible;
                Console.WriteLine($"[STATION TEST] Capsule debug {(_stationPlayerCharacter.CapsuleDebugVisible ? "ON" : "OFF")}");
            }
            if (keyboardState.IsKeyDown(Keys.R) && _prevKeys.IsKeyUp(Keys.R)) _stationPlayerCharacter.ResetToSpawn();

            using (_performanceDiagnostics.Measure("station.player.update"))
            {
                _stationPlayerCharacter.Update(keyboardState, _stationCharacterCamera, deltaTime, _performanceDiagnostics);
            }
            foreach (StationNpc npc in _stationNpcs)
            {
                using (_performanceDiagnostics.Measure("station.npc.animation.time"))
                {
                    npc.Update(deltaTime);
                }
            }
            using (_performanceDiagnostics.Measure("station.camera.update"))
            {
                _stationCharacterCamera.Update(_stationPlayerCharacter.Position, deltaTime, recenterMouse: true, _stationTestScene, _performanceDiagnostics);
            }
            bool boardPressed = !_stationInteractionKeyHeld && keyboardState.IsKeyDown(Keys.E) && _prevKeys.IsKeyUp(Keys.E);
            if (boardPressed)
            {
                using (_performanceDiagnostics.Measure("station.interaction"))
                {
                    StationInteraction interaction = GetActiveStationInteraction();
                    interaction?.Action?.Invoke();
                }
            }

            IsMouseVisible = false;
        }

        private bool EnsureStationCharacterLoaded()
        {
            if (_stationPlayerCharacter != null && _stationNpcs.Count == RequestedStationNpcCount) return true;
            if (_stationCharacterLoadAttempted) return false;
            _stationCharacterLoadAttempted = true;

            PlayerCharacter player = null;
            List<StationNpc> npcs = new();
            try
            {
                string root = ResolveStationCharacterAssetRoot();
                string modelPath = Path.Combine(root, "Models", "GuyWalking2.glb");
                if (!File.Exists(modelPath)) throw new FileNotFoundException("The station-test character model was not found", modelPath);

                CharacterAsset prototypeAdam = _stationCharacterAssets.GetOrAdd(StationBarSocial.SharedCharacterAssetId, () =>
                {
                    Console.WriteLine($"[STATION TEST] Loading shared Prototype Adam source assets from {root}");
                    (CharacterGltfAsset model, CharacterGltfAnimationClip forward) = CharacterGltfAsset.LoadWithAnimation(modelPath, extractImages: true);
                    Dictionary<CharacterAnimationState, CharacterGltfAnimationClip?> clips = new();
                    clips[CharacterAnimationState.WalkForward] = forward;
                    clips[CharacterAnimationState.Idle] = LoadStationAnimation(root, "GuyIdle.glb") ?? forward;
                    clips[CharacterAnimationState.WalkBackward] = LoadStationAnimation(root, "GuyWalkingBackwards.glb") ?? forward;
                    clips[CharacterAnimationState.RunForward] = LoadStationAnimation(root, "GuyRunning.glb") ?? forward;
                    clips[CharacterAnimationState.StrafeLeft] = LoadStationAnimation(root, "GuyStrafeLeft.glb") ?? forward;
                    clips[CharacterAnimationState.StrafeRight] = LoadStationAnimation(root, "GuyStrafeRight.glb") ?? forward;
                    clips[CharacterAnimationState.Jump] = LoadStationAnimation(root, "GuyJumping.glb") ?? forward;
                    return new CharacterAsset("prototype-adam", model, clips, CharacterModelConfiguration.AdamMixamo);
                });
                CharacterAsset staffAsset = LoadStationStaffCharacterAsset(AlexStaffModel) ?? prototypeAdam;
                CharacterAsset securityAsset = LoadStationStaffCharacterAsset(SwatStaffModel) ?? staffAsset;

                player = new PlayerCharacter(prototypeAdam, _stationTestScene, _stationCharacterSkinningEffect);
                if (RequestedStationNpcCount >= 1)
                {
                    Vector3 position = UseSyntheticPerformancePlacement ? GetPerformanceNpcPosition(0) : _stationTestScene.DockTechnicianPosition;
                    npcs.Add(new StationNpc(
                        "dock-technician",
                        "Dock Technician",
                        staffAsset,
                        position,
                        _stationTestScene.DockTechnicianYawDegrees,
                        2.4f,
                        "Your ship's looking good.",
                        0.0f,
                        interactive: true,
                        skinningEffect: _stationCharacterSkinningEffect));
                }
                if (RequestedStationNpcCount >= 2)
                {
                    Vector3 position = UseSyntheticPerformancePlacement ? GetPerformanceNpcPosition(1) : _stationTestScene.StationAttendantPosition;
                    npcs.Add(new StationNpc(
                        "station-attendant",
                        "Station Attendant",
                        staffAsset,
                        position,
                        _stationTestScene.StationAttendantYawDegrees,
                        2.4f,
                        "Station services aren't available yet.",
                        1.3f,
                        interactive: true,
                        skinningEffect: _stationCharacterSkinningEffect));
                }
                if (RequestedStationNpcCount >= 3)
                {
                    Vector3 position = UseSyntheticPerformancePlacement ? GetPerformanceNpcPosition(2) : _stationTestScene.ShipDealerPosition;
                    npcs.Add(new StationNpc(
                        "ship-dealer",
                        "Ship Dealer",
                        staffAsset,
                        position,
                        _stationTestScene.ShipDealerYawDegrees,
                        2.4f,
                        "I've got ships available, but the sales terminal isn't online yet.",
                        2.17f,
                        interactive: true,
                        skinningEffect: _stationCharacterSkinningEffect));
                }
                foreach (StationSecurityPost post in StationBarSocial.CreateSecurityPosts())
                {
                    if (npcs.Count >= RequestedStationNpcCount) break;
                    npcs.Add(new StationNpc(
                        post.Id,
                        post.DisplayName,
                        securityAsset,
                        UseSyntheticPerformancePlacement ? GetPerformanceNpcPosition(npcs.Count) : post.Position,
                        UseSyntheticPerformancePlacement ? 180.0f : post.YawDegrees,
                        post.InteractionRadius,
                        post.Dialogue,
                        post.IdleOffset,
                        interactive: true,
                        skinningEffect: _stationCharacterSkinningEffect));
                }
                foreach (StationSocialNpcDefinition role in StationBarSocial.CreateRoles())
                {
                    if (npcs.Count >= RequestedStationNpcCount) break;
                    bool performancePlacement = UseSyntheticPerformancePlacement;
                    Vector3 position = performancePlacement
                        ? GetPerformanceNpcPosition(npcs.Count)
                        : role.Position;
                    npcs.Add(new StationNpc(
                        role.Id,
                        role.DisplayName,
                        role.IsStaff ? staffAsset : prototypeAdam,
                        position,
                        performancePlacement ? 180.0f : role.YawDegrees,
                        role.InteractionRadius,
                        role.Dialogue.Text,
                        role.IdleOffset,
                        interactive: true,
                        skinningEffect: _stationCharacterSkinningEffect,
                        interactionRole: role.InteractionRole,
                        hasFutureMissionHook: role.HasFutureMissionHook,
                        dialogueDuration: role.Dialogue.Duration));
                }

                for (int i = npcs.Count; i < RequestedStationNpcCount; i++)
                {
                    npcs.Add(new StationNpc(
                        $"perf-npc-{i + 1}",
                        $"Performance NPC {i + 1}",
                        prototypeAdam,
                        GetPerformanceNpcPosition(i),
                        180.0f,
                        0.0f,
                        string.Empty,
                        i * 0.47f,
                        interactive: false,
                        skinningEffect: _stationCharacterSkinningEffect));
                }

                player.LoadGraphics(GraphicsDevice);
                foreach (StationNpc npc in npcs) npc.LoadGraphics(GraphicsDevice);
                _stationPlayerCharacter = player;
                _stationNpcs.AddRange(npcs);
                Console.WriteLine($"[STATION TEST] Shared Prototype Adam ready: instances={1 + _stationNpcs.Count}, parsedAssets={_stationCharacterAssets.Count}, sharedTextures/materials=true, independentPoses=true");
                return true;
            }
            catch (Exception ex)
            {
                player?.Renderer.Dispose();
                foreach (StationNpc npc in npcs) npc.Dispose();
                Console.WriteLine($"[STATION TEST] Character load failed: {ex}");
                _notificationManager?.ShowMessage("Station test character assets unavailable; see debug console", 5f);
                return false;
            }
        }

        private Vector3 GetPerformanceNpcPosition(int index)
        {
            int characterIndex = index + 1; // The player is character zero.
            if (_performanceVisibleCharacterCount >= 0 && characterIndex >= _performanceVisibleCharacterCount)
                return new Vector3(1000.0f + index * 10.0f, 0.0f, 1000.0f + index * 10.0f);

            // Keep diagnostic instances in a compact camera-facing cluster so
            // --perf-characters=1,2,3,6 exercises the intended visible count.
            Vector3 origin = _stationTestScene.SpawnPosition;
            int column = index % 3;
            int row = index / 3;
            return origin + new Vector3((column - 1) * 1.35f, 0.0f, row * 1.45f + 2.0f);
        }

        private static CharacterGltfAnimationClip? LoadStationAnimation(string root, string fileName)
        {
            string path = Path.Combine(root, "Animations", fileName);
            if (!File.Exists(path)) {
                Console.WriteLine($"[STATION TEST] Optional animation missing: {path}");
                return null;
            }
            CharacterGltfAnimationClip clip = CharacterGltfAsset.LoadAnimation(path);
            Console.WriteLine($"[STATION TEST] Loaded {fileName}: {clip.Duration:0.###} sec, channels={clip.ChannelCount}");
            return clip;
        }

        private static string ResolveStationCharacterAssetRoot()
        {
            string configured = Environment.GetEnvironmentVariable("ROGUELANCER_WALKING_ANIMATION_ASSETS") ?? string.Empty;
            List<string> candidates = new();
            if (!string.IsNullOrWhiteSpace(configured)) candidates.Add(configured);
            candidates.Add(Path.Combine(AppContext.BaseDirectory, "Content", "Characters", "Prototype"));
            candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "Content", "Characters", "Prototype"));

            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            for (int i = 0; i < 7 && directory != null; i++, directory = directory.Parent) {
                candidates.Add(Path.Combine(directory.FullName, "WalkingAnimationLab", "Monogame", "Content"));
            }
            string? match = candidates.FirstOrDefault(path => File.Exists(Path.Combine(path, "Models", "GuyWalking2.glb")));
            return match ?? candidates[0];
        }

        /// <summary>A temporary staff model: asset id, folder under Content/Characters, and file prefix.</summary>
        private readonly record struct StationStaffModel(string AssetId, string DisplayName, string FolderName, string FilePrefix, CharacterModelConfiguration Configuration);

        // Alex (prison warden): all existing station staff roles.
        private static readonly StationStaffModel AlexStaffModel =
            new(StationBarSocial.StaffCharacterAssetId, "Alex", "Alex", "Alex", CharacterModelConfiguration.AlexMixamo);

        // SWAT (prison security): the security officers posted around the station.
        private static readonly StationStaffModel SwatStaffModel =
            new(StationBarSocial.SecurityCharacterAssetId, "SWAT", "Swat", "Swat", CharacterModelConfiguration.SwatMixamo);

        /// <summary>
        /// Loads one staff model. Returns null when its assets are missing or
        /// fail to load, so that staff fall back to Adam instead of breaking
        /// the station scene. Clips missing from a pack fall back to its walk.
        /// </summary>
        private CharacterAsset? LoadStationStaffCharacterAsset(StationStaffModel staffModel)
        {
            string modelFileName = $"{staffModel.FilePrefix}Walking.glb";
            string? root = ResolveStationStaffCharacterAssetRoot(staffModel.FolderName, modelFileName);
            if (root == null) {
                Console.WriteLine($"[STATION TEST] {staffModel.DisplayName} staff model not found ({modelFileName}); those staff will use Adam");
                return null;
            }
            try {
                return _stationCharacterAssets.GetOrAdd(staffModel.AssetId, () =>
                {
                    Console.WriteLine($"[STATION TEST] Loading shared {staffModel.DisplayName} staff assets from {root}");
                    string modelPath = Path.Combine(root, "Models", modelFileName);
                    (CharacterGltfAsset model, CharacterGltfAnimationClip forward) = CharacterGltfAsset.LoadWithAnimation(modelPath, extractImages: true);
                    CharacterGltfAnimationClip? Optional(string clip) =>
                        File.Exists(Path.Combine(root, "Animations", $"{staffModel.FilePrefix}{clip}.glb"))
                            ? LoadStationAnimation(root, $"{staffModel.FilePrefix}{clip}.glb")
                            : null;
                    Dictionary<CharacterAnimationState, CharacterGltfAnimationClip?> clips = new();
                    clips[CharacterAnimationState.WalkForward] = forward;
                    clips[CharacterAnimationState.Idle] = Optional("Idle") ?? forward;
                    clips[CharacterAnimationState.WalkBackward] = Optional("WalkingBackwards") ?? forward;
                    clips[CharacterAnimationState.RunForward] = Optional("Running") ?? forward;
                    clips[CharacterAnimationState.StrafeLeft] = Optional("StrafeLeft") ?? forward;
                    clips[CharacterAnimationState.StrafeRight] = Optional("StrafeRight") ?? forward;
                    // Staff packs have no jump clip; staff NPCs never jump.
                    clips[CharacterAnimationState.Jump] = Optional("Jumping") ?? forward;
                    return new CharacterAsset(staffModel.AssetId, model, clips, staffModel.Configuration);
                });
            }
            catch (Exception ex) {
                Console.WriteLine($"[STATION TEST] {staffModel.DisplayName} staff model failed to load; those staff will use Adam: {ex}");
                return null;
            }
        }

        private static string? ResolveStationStaffCharacterAssetRoot(string folderName, string modelFileName)
        {
            string configured = Environment.GetEnvironmentVariable("ROGUELANCER_STAFF_CHARACTER_ASSETS") ?? string.Empty;
            List<string> candidates = new();
            if (!string.IsNullOrWhiteSpace(configured)) candidates.Add(Path.Combine(configured, folderName));
            candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "Content", "Characters", folderName));
            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            for (int i = 0; i < 7 && directory != null; i++, directory = directory.Parent) {
                candidates.Add(Path.Combine(directory.FullName, "Content", "Characters", folderName));
            }
            return candidates.FirstOrDefault(path => File.Exists(Path.Combine(path, "Models", modelFileName)));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                foreach (StationNpc npc in _stationNpcs) npc.Dispose();
                _stationNpcs.Clear();
                _stationPlayerCharacter?.Renderer.Dispose();
                _stationCharacterAssets.Dispose();
                _stationTestScene?.Dispose();
                _stationCharacterEffect?.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void EndDraw() {
            _prevKeys = Keyboard.GetState();
            _prevMouseState = Mouse.GetState();
            _performanceDiagnostics.BeginEndDraw();
            CaptureLaneReviewFrame();
            try
            {
                base.EndDraw();
            }
            finally
            {
                _performanceDiagnostics.EndEndDraw();
            }
        }

        protected override void Draw(GameTime gameTime)
        {
            _performanceDiagnostics.BeginDraw(gameTime, _stationTestMode);
            try
            {
                DrawCore(gameTime);
                base.Draw(gameTime);
            }
            finally
            {
                _performanceDiagnostics.EndDrawBody();
            }
        }

        private void DrawCore(GameTime gameTime) {
            if (_stationTestMode) {
                DrawStationTestMode(gameTime);
                return;
            }

            GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Black, 1.0f, 0);

            // === 3D RENDERING PHASE ===
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.SamplerStates[0] = SamplerState.LinearWrap;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            // Draw starfield
            _starfield.Draw(_camera.View, _camera.Projection, _camera.Position, _playerShip.Velocity);

            // Reset render states
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            // Draw Sun
            if (_sun != null && _camera != null) {
                Vector3 lightDir = _sun.GetLightDirection(_camera.Position);
                _sun.Draw(_camera.View, _camera.Projection);

                if (gameTime.TotalGameTime.TotalSeconds % 5 < 0.016) {
                    float distFromCamera = Vector3.Distance(_sun.Position, _camera.Position);
                    Console.WriteLine($"[DEBUG SUN] Drawing sun at {_sun.Position}");
                    Console.WriteLine($"[DEBUG SUN] Distance from camera: {distFromCamera:F2} units");
                }
            }

            // Reset render states
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            // Draw Planets
            if (_planetManager != null && _camera != null && _sun != null) {
                Vector3 lightDir = _sun.GetLightDirection(Vector3.Zero);
                _planetManager.Draw(_camera, lightDir);
            }

            // Reset render states
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            // Draw Stations
            if (_stationManager != null && _camera != null && _sun != null) {
                Vector3 lightDir = _sun.GetLightDirection(Vector3.Zero);
                _stationManager.Draw(_camera, lightDir);
            }

            // Draw Jump Holes
            if (_jumpHoleManager != null && _camera != null) {
                _jumpHoleManager.Draw3D(_camera.View, _camera.Projection, _camera.Position);
            }

            // Draw Tradelane Rings
            if (_tradelaneManager != null && _camera != null && _sun != null) {
                Vector3 lightDir = _sun.GetLightDirection(Vector3.Zero);
                _tradelaneManager.Draw3D(_camera.View, _camera.Projection, lightDir);
            }

            // Reset render states
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            // Draw ship
            _playerShip.Draw(_camera.View, _camera.Projection, _lightDirection);

            // Draw space objects
            foreach (var spaceObject in _spaceObjects) {
                if (spaceObject.Model != null) {
                    Matrix world = Matrix.CreateScale(1.0f) * Matrix.CreateTranslation(spaceObject.Position);
                    foreach (var mesh in spaceObject.Model.Meshes) {
                        foreach (BasicEffect effect in mesh.Effects) {
                            effect.World = world;
                            effect.View = _camera.View;
                            effect.Projection = _camera.Projection;
                            effect.EnableDefaultLighting();
                            effect.DirectionalLight0.Direction = _lightDirection;
                        }
                        mesh.Draw();
                    }
                }
            }

            // Reset render states
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

            // Draw NPC ships
            int drawnNpcCount = 0;
            int skippedNpcCount = 0;
            foreach (var npc in _npcShips) {
                if (npc.IsDestroyed) {
                    skippedNpcCount++;
                    continue;
                }
                if (npc.Model == null) {
                    Console.WriteLine($"[DRAW] NPC {npc.Name} has no model!");
                    skippedNpcCount++;
                    continue;
                }

                npc.Draw(_camera.View, _camera.Projection, _lightDirection);
                drawnNpcCount++;
            }

            if (gameTime.TotalGameTime.TotalSeconds % 2 < 0.016f) {
                Console.WriteLine($"[DRAW] NPC Stats - Total: {_npcShips.Count}, Drawn: {drawnNpcCount}, Skipped: {skippedNpcCount}");
            }

            // Draw wrecks
            foreach (var wreck in _wrecks) {
                wreck.Draw(_camera.View, _camera.Projection, _lightDirection);
            }

            // Draw cargo pods
            _lootManager?.Draw(_camera.View, _camera.Projection);

            // Draw reference markers
            var oldDepth = GraphicsDevice.DepthStencilState;
            GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;

            foreach (var marker in _markers) {
                if (_laneReviewMode != null) break; // clean captures for --lane-review
                marker.Draw(_camera.View, _camera.Projection);
            }

            // Draw motion trail
            _motionTrail.Draw(_camera.View, _camera.Projection);

            GraphicsDevice.DepthStencilState = oldDepth;

            // Draw player ship engine glows (state-based intensity now handled internally)
            _engineGlow.DrawEngineGlows(GraphicsDevice, _playerShip, _camera, _playerShip.GetThrottle());

            // Draw NPC ship engine glows
            foreach (var npc in _npcShips) {
                if (!npc.IsDestroyed) {
                    _engineGlow.DrawNpcEngineGlows(npc, _camera);
                }
            }

            // Draw cruise sparks
            _cruiseSparks.Draw(_camera);

            // Draw charge particles
            _chargeParticles.Draw(_camera);

            // Draw damage smoke
            _damageSmokeParticles.Draw(_camera);

            // Draw explosion particles
            _explosionParticles.Draw(_camera);

            // Draw hit impact particles
            _hitImpactParticles.Draw(_camera);

            // Draw weapon projectiles
            _weaponSystem.Draw(_camera);

            // Draw missile projectiles
            _missileSystem?.Draw(_camera);

            // Draw mines
            _mineSystem?.Draw(_camera);

            // Draw countermeasures
            _countermeasureSystem?.Draw(_camera);

            // Draw NPC weapon projectiles
            _npcWeaponSystem?.Draw(_camera);

            // Draw 3D mission markers, waypoint path arrows, and proximity halos
            _missionMarkerRenderer?.Draw3D(_camera.View, _camera.Projection, _playerShip.Position, _missionWaypointSystem);

            // Draw tradelane energy effects
            if (_tradelaneManager != null && _camera != null) {
                _tradelaneManager.DrawEnergyEffects(_camera.View, _camera.Projection);
            }

            // Draw engine trail
            _engineTrail.Draw(_camera);

            // === 2D UI RENDERING PHASE ===
            GraphicsDevice.DepthStencilState = DepthStencilState.None;
            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
            GraphicsDevice.SamplerStates[0] = SamplerState.LinearClamp;

            // Draw HUD
            DrawHUD();

        }

        private void DrawStationTestMode(GameTime gameTime)
        {
            GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(8, 11, 16), 1.0f, 0);
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            GraphicsDevice.SamplerStates[0] = SamplerState.LinearWrap;

            if (_stationTestScene != null && _stationCharacterCamera != null && _stationPlayerCharacter != null) {
                using (_performanceDiagnostics.Measure("station.geometry.draw"))
                {
                    _performanceDiagnostics.AddCounter("station.geometry.draws");
                    _stationTestScene.Draw(_stationCharacterCamera.View, _stationCharacterCamera.Projection);
                }
                using (_performanceDiagnostics.Measure("station.ship.draw"))
                {
                    _performanceDiagnostics.AddCounter("station.ship.draws");
                    _stationTestScene.DrawShipModel(_playerShip, _stationCharacterCamera.View, _stationCharacterCamera.Projection, _lightDirection);
                }
                BoundingFrustum frustum = new(_stationCharacterCamera.View * _stationCharacterCamera.Projection);
                int activeCharacterCount = 1 + _stationNpcs.Count;
                int visibleCharacterCount = 0;
                int culledCharacterCount = 0;
                if (_stationPlayerCharacter.Renderer.IsVisible(_stationPlayerCharacter.WorldMatrix, frustum))
                {
                    visibleCharacterCount++;
                    using (_performanceDiagnostics.Measure("station.pose.update")) _stationPlayerCharacter.UpdatePose(_performanceDiagnostics);
                    using (_performanceDiagnostics.Measure("station.character.draw"))
                    {
                        _stationPlayerCharacter.Renderer.Draw(
                            _stationCharacterEffect,
                            _stationPlayerCharacter.WorldMatrix,
                            _stationCharacterCamera.View,
                            _stationCharacterCamera.Projection,
                            Color.White,
                            new Vector3(0.30f, 0.34f, 0.44f),
                            new Vector3(0.58f, 0.64f, 0.78f),
                            new Vector3(-0.35f, -0.85f, -0.40f),
                            _performanceDiagnostics);
                }
                }
                else culledCharacterCount++;

                foreach (StationNpc npc in _stationNpcs)
                {
                    Matrix world = npc.WorldMatrix;
                    if (!npc.Renderer.IsVisible(world, frustum))
                    {
                        culledCharacterCount++;
                        continue;
                    }

                    visibleCharacterCount++;
                    using (_performanceDiagnostics.Measure("station.pose.update")) npc.UpdatePose(_performanceDiagnostics);
                    using (_performanceDiagnostics.Measure("station.character.draw"))
                    {
                        npc.Renderer.Draw(
                            _stationCharacterEffect,
                            world,
                            _stationCharacterCamera.View,
                            _stationCharacterCamera.Projection,
                            Color.White,
                            new Vector3(0.30f, 0.34f, 0.44f),
                            new Vector3(0.58f, 0.64f, 0.78f),
                            new Vector3(-0.35f, -0.85f, -0.40f),
                            _performanceDiagnostics);
                    }
                }
                _performanceDiagnostics.AddCounter("station.characters.active", activeCharacterCount);
                _performanceDiagnostics.AddCounter("station.characters.visible", visibleCharacterCount);
                _performanceDiagnostics.AddCounter("station.characters.culled", culledCharacterCount);
                _performanceDiagnostics.AddCounter("station.characters.skinned.frame", visibleCharacterCount);
                _performanceDiagnostics.AddCounter("station.character.draw.calls.frame", visibleCharacterCount * _stationPlayerCharacter.Renderer.DrawCallCount);
                int vertexUploadBytesPerCharacter = _stationPlayerCharacter.Renderer.IsGpuSkinningEnabled ? 0 : _stationPlayerCharacter.Renderer.SourceVertexBytesPerFrame;
                _performanceDiagnostics.AddCounter("station.character.vertex.upload.bytes.frame", visibleCharacterCount * vertexUploadBytesPerCharacter);
                _performanceDiagnostics.AddCounter("station.character.bone.upload.bytes.frame", visibleCharacterCount * _stationPlayerCharacter.Renderer.BonePaletteUploadBytesPerFrame);
                using (_performanceDiagnostics.Measure("station.debug.draw"))
                {
                    _stationPlayerCharacter.DrawDebug(GraphicsDevice, _stationCharacterEffect, _stationCharacterCamera.View, _stationCharacterCamera.Projection);
                }
            }

            GraphicsDevice.DepthStencilState = DepthStencilState.None;
            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            GraphicsDevice.SamplerStates[0] = SamplerState.LinearClamp;
            using (_performanceDiagnostics.Measure("station.hud.draw"))
            {
                DrawStationTestHud();
            }
        }

        private void DrawStationTestHud()
        {
            if (_font == null || _pixel == null || _stationPlayerCharacter == null) return;
            _spriteBatch.Begin();
            int width = GraphicsDevice.Viewport.Width;
            int height = GraphicsDevice.Viewport.Height;
            DrawStationSignage();
            if (_stationShipDealerUI?.IsOpen == true ||
                _stationEquipmentDealerUI?.IsOpen == true ||
                _stationCommodityTraderUI?.IsOpen == true ||
                _stationMissionBoardUI?.IsOpen == true)
            {
                if (_stationShipDealerUI?.IsOpen == true)
                {
                    _stationShipDealerUI.Draw(_spriteBatch, GraphicsDevice);
                }
                else if (_stationEquipmentDealerUI?.IsOpen == true)
                {
                    _stationEquipmentDealerUI?.Draw(_spriteBatch, GraphicsDevice);
                }
                else if (_stationCommodityTraderUI?.IsOpen == true)
                {
                    _stationCommodityTraderUI?.Draw(_spriteBatch, GraphicsDevice);
                }
                else
                {
                    _stationMissionBoardUI?.Draw(_spriteBatch, GraphicsDevice);
                }
                _spriteBatch.End();
                return;
            }
            int panelHeight = _stationPlayerCharacter.CapsuleDebugVisible ? 220 : 112;
            int panelWidth = _stationPlayerCharacter.CapsuleDebugVisible ? 540 : 390;
            Rectangle panel = new(16, 16, panelWidth, panelHeight);
            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.62f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 3), Color.Gold * 0.9f);
            string sessionTitle = _stationSession?.IsRealDockedSession == true
                ? $"ROGUELANCER // {_stationSession.StationDisplayName.ToUpperInvariant()}"
                : "ROGUELANCER // STATION TEST BAY";
            string exitLabel = _stationSession?.IsRealDockedSession == true
                ? "F10 / ESC  emergency launch"
                : "F10 / ESC  return to spaceflight";
            _spriteBatch.DrawString(_font, sessionTitle, new Vector2(panel.X + 12, panel.Y + 9), Color.Gold);
            _spriteBatch.DrawString(_font, exitLabel, new Vector2(panel.X + 12, panel.Y + 31), Color.White);
            _spriteBatch.DrawString(_font, "WASD move   Shift run   Space jump   Mouse camera", new Vector2(panel.X + 12, panel.Y + 52), Color.LightGray);
            _spriteBatch.DrawString(_font, "F12 capsule debug   R reset", new Vector2(panel.X + 12, panel.Y + 73), Color.LightGray);
            string state = $"{_stationPlayerCharacter.StateLabel} | {( _stationPlayerCharacter.IsGrounded ? "grounded" : "airborne")}";
            _spriteBatch.DrawString(_font, state, new Vector2(panel.X + 12, panel.Y + 94), Color.Cyan);
            if (_stationPlayerCharacter.CapsuleDebugVisible && _stationCharacterCamera != null)
            {
                Vector3 velocity = _stationPlayerCharacter.ActualHorizontalVelocity;
                Vector3 requested = _stationPlayerCharacter.RequestedMovement;
                Vector3 requestedDirection = _stationPlayerCharacter.RequestedMovementDirection;
                Vector3 logical = _stationPlayerCharacter.LogicalForward;
                Vector3 rendered = _stationPlayerCharacter.RenderedModelForward;
                Vector3 cameraForward = _stationCharacterCamera.CameraForward;
                Vector3 cameraRight = _stationCharacterCamera.CameraRight;
                _spriteBatch.DrawString(
                    _font,
                    $"MOVE req({requested.X:0.0},{requested.Z:0.0}) dir({requestedDirection.X:0.00},{requestedDirection.Z:0.00})",
                    new Vector2(panel.X + 12, panel.Y + 115),
                    Color.LightGreen);
                _spriteBatch.DrawString(
                    _font,
                    $"DIR vel({velocity.X:0.0},{velocity.Z:0.0}) logical({logical.X:0.00},{logical.Z:0.00}) model({rendered.X:0.00},{rendered.Z:0.00})",
                    new Vector2(panel.X + 12, panel.Y + 136),
                    Color.LightGreen);
                _spriteBatch.DrawString(
                    _font,
                    $"CAM fwd({cameraForward.X:0.00},{cameraForward.Z:0.00}) right({cameraRight.X:0.00},{cameraRight.Z:0.00})",
                    new Vector2(panel.X + 12, panel.Y + 157),
                    Color.Khaki);
                int npcDebugY = panel.Y + 178;
                foreach (StationNpc npc in _stationNpcs)
                {
                    _spriteBatch.DrawString(
                        _font,
                        $"NPC {npc.DisplayName} | {npc.StateLabel} | {Vector3.Distance(_stationPlayerCharacter.Position, npc.Position):0.0}m",
                        new Vector2(panel.X + 12, npcDebugY),
                        Color.LightSalmon);
                    npcDebugY += 21;
                }
            }

            StationInteraction activeInteraction = GetActiveStationInteraction();
            if (activeInteraction != null)
            {
                Vector2 titleSize = _font.MeasureString(activeInteraction.DisplayLabel);
                Vector2 actionSize = _font.MeasureString(activeInteraction.ActionLabel);
                int promptWidth = (int)MathF.Max(titleSize.X, actionSize.X) + 36;
                int promptHeight = (int)(titleSize.Y + actionSize.Y) + 28;
                int promptX = width / 2 - promptWidth / 2;
                int promptY = height - 112;
                Rectangle prompt = new(promptX, promptY, promptWidth, promptHeight);
                _spriteBatch.Draw(_pixel, prompt, Color.Black * 0.74f);
                _spriteBatch.Draw(_pixel, new Rectangle(prompt.X, prompt.Y, prompt.Width, 3), Color.LightSkyBlue * 0.9f);
                _spriteBatch.DrawString(_font, activeInteraction.DisplayLabel, new Vector2(prompt.X + 18, prompt.Y + 8), Color.White);
                _spriteBatch.DrawString(_font, activeInteraction.ActionLabel, new Vector2(prompt.X + 18, prompt.Y + 8 + titleSize.Y), Color.LightSkyBlue);
            }

            if (_stationDialogueRemaining > 0.0f && !string.IsNullOrEmpty(_stationDialogueText))
            {
                Vector2 dialogueSize = _font.MeasureString(_stationDialogueText);
                int dialogueWidth = (int)dialogueSize.X + 36;
                int dialogueHeight = (int)dialogueSize.Y + 24;
                Rectangle dialogue = new(width / 2 - dialogueWidth / 2, height - 190, dialogueWidth, dialogueHeight);
                _spriteBatch.Draw(_pixel, dialogue, Color.Black * 0.82f);
                _spriteBatch.Draw(_pixel, new Rectangle(dialogue.X, dialogue.Y, dialogue.Width, 3), Color.Gold * 0.9f);
                _spriteBatch.DrawString(_font, _stationDialogueText, new Vector2(dialogue.X + 18, dialogue.Y + 9), Color.White);
            }

            if (_stationBribeOffer != null)
            {
                int bribeWidth = 760;
                int bribeHeight = 112;
                Rectangle bribePanel = new(width / 2 - bribeWidth / 2, height - 330, bribeWidth, bribeHeight);
                _spriteBatch.Draw(_pixel, bribePanel, Color.Black * 0.88f);
                _spriteBatch.Draw(_pixel, new Rectangle(bribePanel.X, bribePanel.Y, bribePanel.Width, 3), Color.Gold);
                _spriteBatch.DrawString(_font, "REPUTATION ASSISTANCE", new Vector2(bribePanel.X + 16, bribePanel.Y + 12), Color.Gold);
                _spriteBatch.DrawString(
                    _font,
                    $"{_stationBribeOffer.TargetFactionDisplayName}: {ReputationManager.FormatStanding(_stationBribeOffer.CurrentReputation)} -> {ReputationManager.FormatStanding(_stationBribeOffer.ResultingReputation)}",
                    new Vector2(bribePanel.X + 16, bribePanel.Y + 39),
                    Color.White);
                bool canAffordBribe = _stationBribeOffer.CanAfford && _playerCredits?.CanAfford(_stationBribeOffer.CreditCost) == true;
                _spriteBatch.DrawString(
                    _font,
                    $"Cost: {_stationBribeOffer.CreditCost:N0} CR | {(canAffordBribe ? "ENTER: ACCEPT" : "INSUFFICIENT CREDITS")} | ESC: DECLINE",
                    new Vector2(bribePanel.X + 16, bribePanel.Y + 68),
                    canAffordBribe ? Color.Lime : Color.OrangeRed);
            }

            _notificationManager?.Draw(_spriteBatch);

            string footer = $"Surface: {_stationPlayerCharacter.SurfaceLabel}   slope {_stationPlayerCharacter.SlopeAngleDegrees:0.0} deg   local scale: 1 unit = 1m";
            Vector2 footerPos = new(16, height - 32);
            _spriteBatch.Draw(_pixel, new Rectangle(0, height - 45, width, 45), Color.Black * 0.55f);
            _spriteBatch.DrawString(_font, footer, footerPos, Color.LightGray);
            _spriteBatch.End();
        }

        private void DrawStationSignage()
        {
            if (_stationCharacterCamera == null || _font == null || _pixel == null) return;

            DrawStationSign("DOCKING BAY 01", new Vector3(0.0f, 7.15f, 16.85f), Color.Gold, 0.72f);
            DrawStationSign("SERVICE ACCESS", new Vector3(-13.55f, 3.25f, 6.5f), Color.LightSkyBlue, 0.60f);
            DrawStationSign("STATION INTERIOR", new Vector3(0.0f, 5.35f, 16.75f), Color.LightSkyBlue, 0.55f);
            DrawStationSign("SERVICE CORRIDOR", new Vector3(0.0f, 4.25f, 22.5f), Color.LightSkyBlue, 0.52f);
            DrawStationSign("MAIN CONCOURSE", new Vector3(0.0f, 7.25f, 30.1f), Color.Gold, 0.62f);
            DrawStationSign("SHIP DEALER", new Vector3(7.0f, 4.1f, 34.25f), Color.Gold, 0.62f);
            DrawStationSign("EQUIPMENT", new Vector3(7.4f, 4.0f, 41.2f), Color.LightSkyBlue, 0.58f);
            DrawStationSign("COMMODITY TRADER", new Vector3(-2.75f, 4.0f, 41.1f), Color.LimeGreen, 0.48f);
            DrawStationSign("BAR", new Vector3(-7.25f, 5.55f, 39.9f), Color.LightSkyBlue, 0.62f);
            DrawStationSign("SOCIAL FLOOR", new Vector3(-7.25f, 3.55f, 48.95f), Color.Gold, 0.48f);
            DrawStationSign("MISSION BOARD", new Vector3(-14.05f, 3.75f, 56.0f), Color.Gold, 0.42f);
            DrawStationSign("BACK ROOM // OFFLINE", new Vector3(-1.05f, 2.65f, 60.75f), Color.LightSkyBlue, 0.36f);
        }

        private void DrawStationSign(string text, Vector3 worldPosition, Color color, float scale)
        {
            Vector3 screen = GraphicsDevice.Viewport.Project(
                worldPosition,
                _stationCharacterCamera!.Projection,
                _stationCharacterCamera.View,
                Matrix.Identity);
            if (screen.Z < 0.0f || screen.Z > 1.0f || screen.X < -200.0f || screen.X > GraphicsDevice.Viewport.Width + 200.0f || screen.Y < -100.0f || screen.Y > GraphicsDevice.Viewport.Height + 100.0f) return;

            Vector2 measured = _font!.MeasureString(text) * scale;
            Rectangle background = new(
                (int)(screen.X - measured.X * 0.5f - 7.0f),
                (int)(screen.Y - measured.Y * 0.5f - 4.0f),
                (int)measured.X + 14,
                (int)measured.Y + 8);
            _spriteBatch.Draw(_pixel!, background, Color.Black * 0.48f);
            _spriteBatch.DrawString(_font, text, new Vector2(screen.X - measured.X * 0.5f, screen.Y - measured.Y * 0.5f), color, 0.0f, Vector2.Zero, scale, SpriteEffects.None, 0.0f);
        }

        private void DrawHUD() {
            // Draw jump transit effect (uses its own sprite batch, must be drawn first)
            if (_jumpHoleManager?.IsInTransit == true) {
                _jumpHoleManager.DrawHUD(null);
                return;
            }

            _spriteBatch.Begin();

            // If docked, draw station UI instead of regular HUD
            if (_stationDockUI?.IsDocked == true) {
                _stationDockUI.Draw(_spriteBatch, GraphicsDevice, _playerCredits, _playerShip);
                } else {
            // Regular HUD when not docked
                // If system map is open, draw it instead of normal HUD
                if (_systemMap?.IsVisible == true) {
                    _systemMap.Draw(_spriteBatch);
                } else {
                    DrawStatusPanel();
                    DrawCurrentTargetDisplay();
                    DrawFirstDockOnboardingHint();
                    DrawSpaceObjectBrackets();
                    DrawGotoStatus();
                    DrawSunDistanceIndicator();
                    DrawCrosshair();
                    DrawCoordinates();
                    DrawActiveMissionsHUD();
                    DrawActiveTradePlanHUD();
                    DrawPiracyDemandHUD();
                    DrawNpcPirateCargoDemandHUD();

                    // Draw mission guidance overlay (distance, arrows, proximity alerts)
                    _missionGuidanceHUD?.Draw(_spriteBatch, GraphicsDevice, _camera, _playerShip.Position, _missionWaypointSystem);

                    // Draw jump hole proximity prompt
                    _jumpHoleManager?.DrawHUD(_spriteBatch);

                    // Draw tradelane HUD (proximity prompt / transit status)
                    _tradelaneManager?.DrawHUD(_spriteBatch);

                    // Draw cargo pod tractor hint when nearby
                    _lootManager?.DrawHUD(_spriteBatch);

                    // Phase 87: discoverable derelict proximity hint (live-only).
                    DrawDerelictHUD();

                    // Draw current system name
                    DrawSystemName();

                    // Draw notifications
                    _notificationManager.Draw(_spriteBatch);

                    // Draw autopilot nav arrow
                    if (_gotoAutopilot != null)
                        _gotoAutopilot.DrawHUD(_spriteBatch, _camera.View, _camera.Projection, GraphicsDevice.Viewport);
                }
            }

            _spriteBatch.End();
        }

        /// <summary>
        /// Draw the current system name in the top-left corner
        /// </summary>
        private void DrawPiracyDemandHUD()
        {
            // Phase 86: HudText is a live-only computed projection of the
            // current active demand (empty whenever no demand is active), so
            // this line can only ever render the live target/countdown while
            // a demand is open. Resolution feedback travels through the
            // notification path instead. It can never show a retained
            // post-resolution message.
            if (_font == null || _piracyDemand == null || string.IsNullOrWhiteSpace(_piracyDemand.HudText))
                return;

            string text = _piracyDemand.HudText;
            Vector2 position = new Vector2(10f, 42f);
            _spriteBatch.DrawString(_font, text, position + Vector2.One, Color.Black * 0.7f);
            _spriteBatch.DrawString(_font, text, position, Color.Orange);
        }

        private void DrawNpcPirateCargoDemandHUD()
        {
            if (_font == null || _npcPirateCargoDemand == null)
                return;

            // Phase 83: while the authoritative Phase 81 demand is active, the
            // bounded hail panel is the single presentation of the encounter.
            // The old single-line prompt is suppressed so the demand is never
            // shown twice. The panel owns no state: it disappears the instant
            // the service reports no active demand (comply, refuse, timeout,
            // death, despawn, dock, or system transition).
            if (_pirateDemandHail != null && _pirateDemandHail.TryBuildSnapshot(out PirateDemandHailSnapshot snapshot))
            {
                DrawPirateDemandHailPanel(snapshot);
                return;
            }

            // Phase 84: the bounded response acknowledgement replaces the old
            // single-line result text while it is active.
            if (_pirateDemandHail != null && _pirateDemandHail.TryGetAcknowledgement(out PirateDemandHailAcknowledgement acknowledgement))
            {
                DrawPirateDemandHailAcknowledgement(acknowledgement);
                return;
            }

            // Phase 85: HudText is a live-only computed projection of the
            // current active demand (empty whenever no demand is active), so
            // this fallback can only ever render current demand text while the
            // hail snapshot is momentarily unavailable. It can never show a
            // retained post-resolution message.
            if (string.IsNullOrWhiteSpace(_npcPirateCargoDemand.HudText))
                return;

            string text = _npcPirateCargoDemand.HudText;
            Vector2 position = new Vector2(10f, 64f);
            _spriteBatch.DrawString(_font, text, position + Vector2.One, Color.Black * 0.7f);
            _spriteBatch.DrawString(_font, text, position, Color.IndianRed);
        }

        private void DrawPirateDemandHailPanel(PirateDemandHailSnapshot snapshot)
        {
            PirateDemandHailLayout layout = PirateDemandHailPresentation.BuildLayout(
                GraphicsDevice.Viewport.Width,
                snapshot.CargoLines.Count);
            Rectangle panel = layout.Panel;

            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.62f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 2), Color.IndianRed);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Bottom - 2, panel.Width, 2), Color.IndianRed);

            int x = panel.X + PirateDemandHailPresentation.PanelPadding;
            int y = panel.Y + PirateDemandHailPresentation.PanelPadding;

            _spriteBatch.DrawString(_font, snapshot.HeaderText, new Vector2(x, y), Color.IndianRed);
            y += PirateDemandHailPresentation.HeaderLineHeight;
            _spriteBatch.DrawString(_font, snapshot.SpeakerText, new Vector2(x, y), Color.White);
            y += PirateDemandHailPresentation.HeaderLineHeight;
            _spriteBatch.DrawString(_font, snapshot.TitleText, new Vector2(x, y), Color.Gold);
            y += PirateDemandHailPresentation.HeaderLineHeight;

            foreach (PirateDemandHailCargoLine line in snapshot.CargoLines)
            {
                _spriteBatch.DrawString(_font, line.DisplayText, new Vector2(x + 10, y), Color.White * 0.95f);
                y += PirateDemandHailPresentation.CargoLineHeight;
            }

            _spriteBatch.DrawString(_font, snapshot.CountdownText, new Vector2(x, y), Color.Orange);
            y += PirateDemandHailPresentation.HeaderLineHeight;

            // Phase 84: the active response choice carries a clear visual
            // focus/hover state. Focus is the default selection, hover follows
            // the pointer; both are presentation-only.
            bool complyFocused = _pirateDemandHail != null && _pirateDemandHail.FocusedResponse == PirateHailResponse.Comply;
            bool complyHovered = _pirateDemandHail != null && _pirateDemandHail.HoveredResponse == PirateHailResponse.Comply;
            bool refuseFocused = _pirateDemandHail != null && _pirateDemandHail.FocusedResponse == PirateHailResponse.Refuse;
            bool refuseHovered = _pirateDemandHail != null && _pirateDemandHail.HoveredResponse == PirateHailResponse.Refuse;
            DrawPirateDemandHailButton(layout.ComplyButton, snapshot.ComplyText, Color.LimeGreen, complyFocused, complyHovered);
            DrawPirateDemandHailButton(layout.RefuseButton, snapshot.RefuseText, Color.OrangeRed, refuseFocused, refuseHovered);
        }

        private void DrawPirateDemandHailButton(Rectangle bounds, string label, Color accent, bool focused, bool hovered)
        {
            bool active = focused || hovered;
            _spriteBatch.Draw(_pixel, bounds, active ? Color.Black * 0.35f : Color.Black * 0.55f);
            if (focused)
            {
                _spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), accent);
                _spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Bottom - 2, bounds.Width, 2), accent);
                _spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, 2, bounds.Height), accent);
                _spriteBatch.Draw(_pixel, new Rectangle(bounds.Right - 2, bounds.Y, 2, bounds.Height), accent);
            }
            else
            {
                _spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), accent);
                _spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Bottom - 2, bounds.Width, 2), accent);
            }
            if (hovered)
            {
                _spriteBatch.Draw(_pixel, new Rectangle(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4), accent * 0.18f);
            }
            _spriteBatch.DrawString(_font, label, new Vector2(bounds.X + 8, bounds.Y + 5), active ? Color.White : accent);
        }

        /// <summary>
        /// Phase 84: draws the bounded response acknowledgement beat that
        /// follows an authoritative Phase 81 resolution. Same panel width and
        /// style as the hail, single bounded line, no buttons, no state.
        /// </summary>
        private void DrawPirateDemandHailAcknowledgement(PirateDemandHailAcknowledgement acknowledgement)
        {
            int panelX = Math.Max(0, (GraphicsDevice.Viewport.Width - PirateDemandHailPresentation.PanelWidth) / 2);
            Rectangle panel = new(panelX, 96, PirateDemandHailPresentation.PanelWidth, PirateDemandHailPresentation.AcknowledgementPanelHeight);

            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.62f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 2), Color.IndianRed);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Bottom - 2, panel.Width, 2), Color.IndianRed);
            _spriteBatch.DrawString(_font, acknowledgement.Text, new Vector2(panel.X + PirateDemandHailPresentation.PanelPadding, panel.Y + PirateDemandHailPresentation.PanelPadding), Color.White);
        }

        /// <summary>
        /// Phase 83: routes a left-click on the hail's COMPLY/REFUSE controls
        /// through the same authoritative Phase 81 response path used by the
        /// keyboard. Returns true when the click was consumed by the hail so it
        /// cannot also select a world object.
        /// </summary>
        private bool HandlePirateDemandHailClick(MouseState mouseState)
        {
            if (_pirateDemandHail == null ||
                !_pirateDemandHail.TryBuildSnapshot(out PirateDemandHailSnapshot snapshot))
            {
                return false;
            }

            PirateDemandHailLayout layout = PirateDemandHailPresentation.BuildLayout(
                GraphicsDevice.Viewport.Width,
                snapshot.CargoLines.Count);
            Point click = new(mouseState.X, mouseState.Y);

            if (layout.ComplyButton.Contains(click))
            {
                _pirateDemandHail.TryComply(_playerShip, out _);
                return true;
            }

            if (layout.RefuseButton.Contains(click))
            {
                _pirateDemandHail.TryRefuse(_playerShip, out _);
                return true;
            }

            return false;
        }

        private void DrawSystemName() {
            if (_font == null) return;

            string systemName = GetSystemDisplayName(_currentSystemIndex);

            Vector2 pos = new Vector2(10, 10);
            _spriteBatch.DrawString(_font, systemName, pos + Vector2.One, Color.Black * 0.5f);
            _spriteBatch.DrawString(_font, systemName, pos, Color.Gold);
        }

        private string GetSystemDisplayName(int systemIndex)
        {
            SystemConfig system = _config?.GetSystem(systemIndex);
            return string.IsNullOrWhiteSpace(system?.Description) ? $"System {systemIndex}" : system.Description;
        }

        /// <summary>
        /// Draw the short first-dock onboarding hint during a fresh, undocked run.
        /// </summary>
        private void DrawFirstDockOnboardingHint() {
            if (_font == null || !ShouldShowFirstDockOnboarding()) {
                return;
            }

            if (!DockNavigation.TryBuildFirstDockHintData(out DockOnboardingHudData dockHint, out _))
            {
                return;
            }

            List<string> lines = new List<string>
            {
                dockHint.PrimaryLine,
                dockHint.SecondaryLine
            };

            float panelWidth = 0f;
            float panelHeight = 0f;
            foreach (string line in lines)
            {
                Vector2 size = _font.MeasureString(line);
                panelWidth = Math.Max(panelWidth, size.X);
                panelHeight += size.Y + 2f;
            }

            panelWidth += 28f;
            panelHeight += 18f;

            float panelX = (GraphicsDevice.Viewport.Width - panelWidth) / 2f;
            float panelY = 80f;

            Rectangle panel = new Rectangle((int)panelX, (int)panelY, (int)panelWidth, (int)panelHeight);
            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.5f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 2), Color.Gold * 0.75f);

            Vector2 titlePos = new Vector2(panel.X + 10, panel.Y + 6);
            _spriteBatch.DrawString(_font, dockHint.HeaderLabel, titlePos, Color.Gold);

            Vector2 cursor = new Vector2(panel.X + 10, panel.Y + 26);
            _spriteBatch.DrawString(_font, dockHint.PrimaryLine, cursor, Color.White);
            cursor.Y += _font.MeasureString(dockHint.PrimaryLine).Y + 2f;
            _spriteBatch.DrawString(_font, dockHint.SecondaryLine, cursor, Color.White);
        }

        /// <summary>
        /// Draw active missions on the in-flight HUD
        /// </summary>
        private void DrawActiveMissionsHUD() {
            if (_font == null || _missionManager == null) return;

            Mission activeMission = _missionManager.ActiveMission;
            if (activeMission == null) return;

            int panelX = 10;
            int panelY = 40;
            int panelWidth = 320;
            int panelHeight = 78;

            _spriteBatch.Draw(_pixel, new Rectangle(panelX, panelY, panelWidth, panelHeight), Color.Black * 0.5f);
            _spriteBatch.Draw(_pixel, new Rectangle(panelX, panelY, panelWidth, 2), Color.Cyan * 0.6f);

            _spriteBatch.DrawString(_font, $"MISSION: {activeMission.Title}", new Vector2(panelX + 8, panelY + 6), Color.Cyan * 0.9f);
            _spriteBatch.DrawString(_font, activeMission.GetHudProgressLine(), new Vector2(panelX + 8, panelY + 30), Color.White);
            string origin = $"Return to: {activeMission.OriginStationName}";
            _spriteBatch.DrawString(_font, origin, new Vector2(panelX + 8, panelY + 52), Color.LightGray);
        }

        private void DrawActiveTradePlanHUD()
        {
            if (_font == null || _tradePlanManager?.ActivePlan == null)
            {
                return;
            }

            TradePlanPresentationState presentation = _tradePlanManager.GetPresentation(_currentSystemIndex, GetSystemDisplayName);
            List<string> lines = presentation.HudLines.ToList();
            if (lines.Count == 0) return;
            if (HasTradePlanResumeAvailable())
            {
                lines.Add(TradePlanPresentation.BuildPausedNavigationLine());
            }

            int panelWidth = 470;
            int panelX = Math.Max(10, GraphicsDevice.Viewport.Width - panelWidth - 20);
            int panelY = 112;
            int lineHeight = 21;
            Rectangle panel = new(panelX, panelY, panelWidth, 24 + lines.Count * lineHeight);
            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.62f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 2), Color.LimeGreen * 0.85f);

            for (int i = 0; i < lines.Count; i++)
            {
                Color color = i == 0 ? Color.LimeGreen :
                    lines[i].StartsWith("NEXT:", StringComparison.OrdinalIgnoreCase) ? Color.Yellow :
                    lines[i].StartsWith("WARNING:", StringComparison.OrdinalIgnoreCase) ||
                    lines[i].StartsWith("ROUTE NO", StringComparison.OrdinalIgnoreCase) ||
                    lines[i].StartsWith("TRADE ROUTE PAUSED", StringComparison.OrdinalIgnoreCase)
                        ? Color.OrangeRed : Color.White;
                _spriteBatch.DrawString(_font, TruncateTradePlanLine(lines[i], 62), new Vector2(panelX + 9, panelY + 5 + i * lineHeight), color);
            }
        }

        private static string TruncateTradePlanLine(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength) return value ?? string.Empty;
            return value.Substring(0, Math.Max(0, maxLength - 3)) + "...";
        }

        /// <summary>
        /// Phase 87: (re)builds the curated derelict world objects for a
        /// system. Derelicts are ordinary SpaceObjects with the shared wreck
        /// model, never NPCs. Transient presentation resets; durable recovery
        /// survives.
        /// </summary>
        private void RefreshDerelictWrecksForSystem(int systemIndex)
        {
            for (int i = _spaceObjects.Count - 1; i >= 0; i--)
            {
                if (_spaceObjects[i] is DerelictWreckObject)
                    _spaceObjects.RemoveAt(i);
            }
            _derelictWrecks.Clear();
            _derelictLastPresentation.Clear();
            _derelictRecovery.ResetTransient();

            foreach (DerelictSite site in DerelictCatalog.GetForSystem(systemIndex))
            {
                var wreck = new DerelictWreckObject(site);
                try
                {
                    if (!string.IsNullOrWhiteSpace(wreck.ModelPath))
                        wreck.Model = Content.Load<Model>(wreck.ModelPath);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[DERELICT] Wreck model unavailable for '{site.SiteId}': {ex.Message}");
                    wreck.Model = null;
                }
                _derelictWrecks.Add(wreck);
                _spaceObjects.Add(wreck);
                _derelictLastPresentation[site.SiteId] = DerelictPresentation.Hidden;
                Console.WriteLine($"[DERELICT] Site '{site.SiteId}' at {site.Position} (system {site.SystemIndex})");
            }
        }

        private bool IsPlayerAliveForDerelict() => _playerShip != null && _playerShip.Hull?.IsDestroyed != true;

        private bool IsDockedForDerelict() => _stationDockUI?.IsDocked == true;

        private bool IsInTransitForDerelict() => _playerShip?.IsTradeLaneTransit == true || _tradelaneManager?.IsInTransit == true;

        /// <summary>
        /// Phase 87 per-frame update: edge-triggered F investigation plus
        /// edge-triggered discovery notifications. Reads live state only.
        /// </summary>
        private void UpdateDerelictInteraction(KeyboardState keyboardState)
        {
            if (_playerShip == null || _derelictWrecks.Count == 0)
                return;

            bool playerAlive = IsPlayerAliveForDerelict();
            bool docked = IsDockedForDerelict();
            bool inTransit = IsInTransitForDerelict();

            foreach (DerelictWreckObject wreck in _derelictWrecks)
            {
                DerelictSite site = DerelictCatalog.GetById(wreck.SiteId);
                if (site == null)
                    continue;

                DerelictPresentation presentation = _derelictRecovery.GetPresentation(
                    site, _playerShip.Position, _currentSystemIndex, playerAlive, docked);
                _derelictLastPresentation.TryGetValue(site.SiteId, out DerelictPresentation previous);
                if (presentation != previous)
                {
                    _derelictLastPresentation[site.SiteId] = presentation;
                    if (presentation == DerelictPresentation.UnidentifiedSignal)
                        _notificationManager?.ShowMessage("Unidentified signal detected", 3f);
                    else if (presentation == DerelictPresentation.IdentifiedWreck)
                        _notificationManager?.ShowMessage(site.DisplayName, 3f);
                }
            }

            bool investigatePressed = keyboardState.IsKeyDown(DerelictRecoveryService.InvestigateKey) &&
                _prevKeys.IsKeyUp(DerelictRecoveryService.InvestigateKey);
            if (!investigatePressed)
                return;

            // Resolve the nearest recoverable site in this system; wrong
            // system, docked, destroyed, or transit states fail in CanRecover.
            DerelictSite nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (DerelictWreckObject wreck in _derelictWrecks)
            {
                DerelictSite site = DerelictCatalog.GetById(wreck.SiteId);
                if (site == null || site.SystemIndex != _currentSystemIndex)
                    continue;
                float distance = Vector3.Distance(_playerShip.Position, site.Position);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = site;
                }
            }

            if (nearest == null)
                return;

            // Only surface feedback when the player is plausibly interacting
            // with the wreck (identified or closer, or already salvaged while
            // nearby); distant accidental presses stay silent.
            DerelictPresentation current = _derelictRecovery.GetPresentation(
                nearest, _playerShip.Position, _currentSystemIndex, playerAlive, docked);
            DerelictRecoveryResult result = _derelictRecovery.TryRecover(
                nearest, _playerShip.Position, _currentSystemIndex, playerAlive, docked, inTransit, _lootManager);
            if (result.Success)
            {
                _notificationManager?.ShowMessage($"Salvage released - {result.SpawnedPods.Count} cargo pods", 4f);
                Console.WriteLine($"[DERELICT] '{nearest.SiteId}' recovered: {result.SpawnedPods.Count} pods released");
            }
            else if (current != DerelictPresentation.Hidden)
            {
                _notificationManager?.ShowMessage(result.FailureReason, 2f);
            }
        }

        private void DrawDerelictHUD()
        {
            if (_font == null || _playerShip == null || _derelictWrecks.Count == 0)
                return;

            bool playerAlive = IsPlayerAliveForDerelict();
            bool docked = IsDockedForDerelict();
            string best = null;
            float bestDistance = float.MaxValue;
            foreach (DerelictWreckObject wreck in _derelictWrecks)
            {
                DerelictSite site = DerelictCatalog.GetById(wreck.SiteId);
                if (site == null)
                    continue;
                string text = _derelictRecovery.GetHudText(
                    site, _playerShip.Position, _currentSystemIndex, playerAlive, docked);
                if (string.IsNullOrWhiteSpace(text))
                    continue;
                float distance = Vector3.Distance(_playerShip.Position, site.Position);
                if (best == null || distance < bestDistance)
                {
                    best = text;
                    bestDistance = distance;
                }
            }

            if (string.IsNullOrWhiteSpace(best))
                return;

            Vector2 position = new Vector2(10f, 86f);
            _spriteBatch.DrawString(_font, best, position + Vector2.One, Color.Black * 0.7f);
            _spriteBatch.DrawString(_font, best, position, Color.Gold);
        }

        /// <summary>
        /// Handle system change triggered by jump hole transit
        /// </summary>
        private void HandleSystemChange(int newSystemIndex, string arrivalJumpHoleName) {
            int oldSystemIndex = _currentSystemIndex;
            Console.WriteLine($"[SYSTEM CHANGE] Switching from system {oldSystemIndex} to system {newSystemIndex}");
            _policeScanSystem?.Reset();
            _policeContrabandStopCoordinator?.Reset();
            _playerTargetScan?.Reset();
            _policeFugitiveManager?.Reset(Console.WriteLine, "system transition");
            _piracyDemand?.Reset();
            _npcPirateCargoDemand?.Reset();
            _pirateDemandHail?.ClearTransientState();
            _tradeRouteValidation?.RecordSystemChange(oldSystemIndex, newSystemIndex, arrivalJumpHoleName);

            // A jump completion invalidates the old-system world object. Only
            // cancel the GOTO owned by the trade route; mission/user state is
            // kept independent and is rebound below as before.
            if (_tradePlanNavigationTarget != null &&
                ReferenceEquals(_playerShip?.CurrentGotoTarget, _tradePlanNavigationTarget))
            {
                _playerShip.CancelGoto(showNotification: false);
            }
            _tradePlanNavigationTarget = null;
            _tradePlanNavigationRetryQueued = false;
            _tradePlanNavigationRetryAttempts = 0;
            _currentSystemIndex = newSystemIndex;

            // Get arrival position
            Vector3 arrivalPos = _jumpHoleManager.GetArrivalPosition(newSystemIndex, arrivalJumpHoleName);

            // Clear current system objects
            _factionBountyRewards?.Reset();
            _lootManager?.Reset();
            _spaceObjects.Clear();
            _npcShips.Clear();
            _wrecks.Clear();
            _markers.Clear();

            // Reload configuration
            _config.LoadAll();

            // Save/load can change systems without a completed jump-hole transit.
            // Refresh the active jump-hole collection so the loaded system cannot
            // retain the previous system's navigation objects.
            _jumpHoleManager?.LoadJumpHolesForSystem(newSystemIndex);

            // Load the new system config
            SystemConfig newSystem = _config.GetSystem(newSystemIndex);
            if (newSystem != null) {
                Console.WriteLine($"[SYSTEM CHANGE] Loaded: {newSystem.Description}");
                _notificationManager?.ShowMessage($"Entering {newSystem.Description}", 3f);

                // Load planets
                string systemFileName = $"system_{newSystemIndex:D2}_{newSystem.Path}.json";
                try {
                    _planetManager.LoadSystem(systemFileName);
                    foreach (var planet in _planetManager.GetPlanets()) {
                        _spaceObjects.Add(planet);
                    }
                    Console.WriteLine($"[SYSTEM CHANGE] Loaded {_planetManager.GetPlanets().Count} planets");
                } catch (Exception ex) {
                    Console.WriteLine($"[SYSTEM CHANGE] Error loading planets: {ex.Message}");
                }

                // Load stations
                try {
                    _stationManager = new StationManager(Content, GraphicsDevice);
                    _stationManager.LoadStations(newSystemIndex);
                    foreach (var station in _stationManager.GetStations()) {
                        _spaceObjects.Add(station);
                        Console.WriteLine($"[SYSTEM CHANGE] Loaded station: {station.Name}");
                    }
                } catch (Exception ex) {
                    Console.WriteLine($"[SYSTEM CHANGE] Error loading stations: {ex.Message}");
                }

                // Update sun
                _sun = new Sun(GraphicsDevice,
                    new Vector3(newSystem.SunPositionX, newSystem.SunPositionY, newSystem.SunPositionZ),
                    scale: newSystem.SunScale * 15.0f) {
                    EmissiveColor = new Color(255, 220, 180),
                    EmissiveIntensity = newSystem.SunIntensity * 3.0f
                };
                _sun.LoadContent(Content);
                _spaceObjects.Add(new SpaceObject("SUN", _sun.Position, 500f));

                // Add station configs as space objects
                List<StationConfig> stations = _config.GetStationsForSystem(newSystemIndex);
                foreach (StationConfig stationConfig in stations) {
                    var stationObject = new SpaceObject(
                        stationConfig.Description,
                        stationConfig.StartupPosition,
                        stationConfig.Radius
                    );
                    if (!string.IsNullOrEmpty(stationConfig.ModelPath)) {
                        stationObject.ModelPath = stationConfig.ModelPath;
                    } else if (stationConfig.ModelIndex > 0) {
                        ModelConfig modelConf = _config.GetModel(stationConfig.ModelIndex);
                        if (modelConf != null) {
                            stationObject.ModelPath = modelConf.Path;
                        }
                    }
                    _spaceObjects.Add(stationObject);
                }

                // Load models for space objects
                foreach (var spaceObject in _spaceObjects) {
                    if (!string.IsNullOrEmpty(spaceObject.ModelPath)) {
                        try {
                            spaceObject.Model = Content.Load<Model>(spaceObject.ModelPath);
                        } catch (Exception ex) {
                            Console.WriteLine($"[SYSTEM CHANGE] Error loading model for {spaceObject.Name}: {ex.Message}");
                        }
                    }
                }

                // Spawn NPCs
                if (newSystem.NpcPatrols != null) {
                    SpawnNpcsFromConfig(newSystem);
                }

                _trafficManager?.LoadZonesForSystem(newSystemIndex, Console.WriteLine);

                // Load NPC models
                foreach (var npc in _npcShips) {
                    if (!string.IsNullOrEmpty(npc.ModelPath)) {
                        try {
                            npc.Model = Content.Load<Model>(npc.ModelPath);
                        } catch (Exception ex) {
                            Console.WriteLine($"[SYSTEM CHANGE] Error loading NPC model: {ex.Message}");
                            npc.Model = _playerShip.Model;
                        }
                    } else {
                        npc.Model = _playerShip.Model;
                    }
                }

                // Add jump holes
                foreach (var jh in _jumpHoleManager.GetJumpHolesAsSpaceObjects()) {
                    _spaceObjects.Add(jh);
                    Console.WriteLine($"[SYSTEM CHANGE] Jump hole: {jh.Name} at {jh.Position}");
                }

                // Load tradelanes for the new system
                if (_tradelaneManager != null) {
                    _tradelaneManager.LoadTradelanesForSystem(newSystemIndex);
                    _tradelaneManager.LoadContent(Content);
                    foreach (var ring in _tradelaneManager.GetTradelaneSpaceObjects()) {
                        _spaceObjects.Add(ring);
                        Console.WriteLine($"[SYSTEM CHANGE] Tradelane ring: {ring.Name} at {ring.Position}");
                    }
                }

                // Phase 87: curated discoverable derelict(s) for the new
                // system. Transient presentation resets; durable recovery
                // survives the transition.
                RefreshDerelictWrecksForSystem(newSystemIndex);

                // Recreate grid markers
                int gridSize = 20000;
                int gridSpacing = 2000;
                Color markerColor = new Color(0, 255, 255, 180);
                for (int x = -gridSize; x <= gridSize; x += gridSpacing) {
                    for (int z = -gridSize; z <= gridSize; z += gridSpacing) {
                        _markers.Add(new Marker3D(GraphicsDevice, new Vector3(x, 0, z), markerColor, 400f));
                        if ((x / gridSpacing) % 2 == 0 && (z / gridSpacing) % 2 == 0) {
                            _markers.Add(new Marker3D(GraphicsDevice, new Vector3(x, 1000, z), Color.Yellow * 0.6f, 350f));
                            _markers.Add(new Marker3D(GraphicsDevice, new Vector3(x, -1000, z), Color.Red * 0.5f, 350f));
                        }
                    }
                }

                Console.WriteLine($"[SYSTEM CHANGE] Complete! Objects: {_spaceObjects.Count}, NPCs: {_npcShips.Count}");
            } else {
                Console.WriteLine($"[SYSTEM CHANGE] ERROR: System {newSystemIndex} not found!");
            }

            // Move player to arrival position
            _playerShip.Position = arrivalPos;
            _playerShip.Velocity = Vector3.Zero;
            _selectedSpaceObjectIndex = -1;
            _selectedNavTarget = null;

            _missionWorldManager?.RebindActiveMissions(_missionManager?.ActiveMissions ?? Array.Empty<Mission>());

            // This runs after station and jump-hole population so a remote
            // Trade Plan can immediately select its next leg or final station.
            PlotTradePlanNavigation(showNotification: false);

            if (_tradePlanManager?.ActivePlan != null)
            {
                TradePlanPresentationState presentation = _tradePlanManager.GetPresentation(_currentSystemIndex, GetSystemDisplayName);
                _notificationManager?.ShowMessage(
                    TradePlanPresentation.BuildSystemTransitionMessage(
                        GetSystemDisplayName(_currentSystemIndex),
                        presentation.JumpProgress,
                        presentation.IsCurrentSystemFinal),
                    4f);
                if (!string.IsNullOrWhiteSpace(presentation.NextAction))
                    _notificationManager?.ShowMessage(presentation.NextAction, 4f);
            }

            Console.WriteLine($"[SYSTEM CHANGE] Player positioned at {arrivalPos}");
        }
    
        // capture times (seconds after launch) for --lane-review; the game exits after the last one
        private static readonly float[] LaneReviewCaptureTimes = { 2.6f, 3.35f, 3.9f, 4.6f, 6.0f, 8.0f };
        private int _laneReviewCaptureIndex;

        private void CaptureLaneReviewFrame()
        {
            if (_laneReviewMode == null || !_laneReviewApplied || _laneReviewCaptureIndex >= LaneReviewCaptureTimes.Length)
                return;
            if (_laneReviewTimer < LaneReviewCaptureTimes[_laneReviewCaptureIndex])
                return;
            try
            {
                int w = GraphicsDevice.PresentationParameters.BackBufferWidth;
                int h = GraphicsDevice.PresentationParameters.BackBufferHeight;
                var data = new Color[w * h];
                GraphicsDevice.GetBackBufferData(data);
                using var texture = new Texture2D(GraphicsDevice, w, h);
                texture.SetData(data);
                string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "lane-review");
                System.IO.Directory.CreateDirectory(dir);
                string path = System.IO.Path.Combine(dir, $"{_laneReviewMode}_{_laneReviewCaptureIndex}.png");
                using (var stream = System.IO.File.Create(path))
                    texture.SaveAsPng(stream, w, h);
                Console.WriteLine($"[LANE-REVIEW] Captured {path}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LANE-REVIEW] Capture failed: {ex.Message}");
            }
            _laneReviewCaptureIndex++;
            if (_laneReviewCaptureIndex >= LaneReviewCaptureTimes.Length)
                Exit();
        }

        private void ApplyLaneReview(float deltaTime)
        {
            if (_laneReviewMode == null)
                return;
            if (_playerShip == null || _tradelaneManager == null)
            {
                Console.WriteLine($"[LANE-REVIEW] waiting ship={_playerShip != null} lanes={_tradelaneManager != null}");
                return;
            }
            _laneReviewTimer += deltaTime;
            TradeLane lane = _tradelaneManager.GetTradeLanes().FirstOrDefault();
            if (lane == null)
            {
                if (!_laneReviewSystemSwitched && _laneReviewTimer > 0.5f)
                {
                    _laneReviewSystemSwitched = true;
                    _laneReviewTimer = 0f;
                    Console.WriteLine("[LANE-REVIEW] no lane here; switching to system 1");
                    HandleSystemChange(1, null);
                }
                return;
            }
            TradelaneRing entry = lane.GetEntryRing(TradeLaneDirection.Forward);
            if (entry == null)
                return;
            if (!_laneReviewApplied && _laneReviewTimer > 1.0f)
            {
                _laneReviewApplied = true;
                Vector3 forward = lane.GetTravelForward(TradeLaneDirection.Forward);
                float standOff = _laneReviewMode == "enter" ? 300f : 900f;
                _playerShip.Position = entry.Position - forward * standOff + Vector3.Up * 20f;
                _playerShip.Velocity = Vector3.Zero;
                _playerShip.SetFacing(forward);
                if (_laneReviewMode == "overview")
                {
                    // off to the side, looking down the length of the lane
                    Vector3 side = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
                    _playerShip.Position = entry.Position - forward * 700f + side * 420f + Vector3.Up * 160f;
                    Vector3 target = entry.Position + forward * 6000f;
                    _playerShip.SetFacing(Vector3.Normalize(target - _playerShip.Position));
                }
                Console.WriteLine($"[LANE-REVIEW] Parked {standOff:0} before {lane.Config.Name} entry at {entry.Position}");
            }
            if (_laneReviewMode == "enter" && _laneReviewApplied && _laneReviewTimer > 3.0f && !_tradelaneManager.IsInTransit && _laneReviewTimer < 3.2f)
            {
                bool entered = _tradelaneManager.TryEnterTradelaneAt(entry, _playerShip);
                Console.WriteLine($"[LANE-REVIEW] Enter lane: {entered}");
            }
        }
    }
}
