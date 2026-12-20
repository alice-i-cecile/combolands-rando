using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Every game type, method and field the client touches, named in one place.
    ///
    /// Nothing here is referenced at compile time (except <c>Progression.ProgressionRank</c>, see
    /// UnlockGate): the client resolves each symbol by name at runtime, so a Combolands patch can
    /// break a patch group but can never break the build, and a symbol that moves produces one
    /// loud log line instead of a silently missing feature. Verifying this table against a
    /// decompile is the entire porting job after a game update.
    /// </summary>
    internal static class Symbols
    {
        // ---- types (namespace in comment is documentation; resolution matches Type.Name) ----
        internal const string UnlockStateController = "UnlockStateController"; // Progression
        internal const string GetUnlockStateForGuild = "GetUnlockStateForGuild";          // UnlockStateController (GamePieceCategory)
        internal const string CurrentLevel = "CurrentLevel";                              // UnlockState.GuildUnlockState field, int
        internal const string GuildStateIsUnlocked = "IsUnlocked";                        // UnlockState.GuildUnlockState field, bool
        internal const string UnlockScreenGuild = "UnlockScreenGuild";                    // UI.EndingScreens
        internal const string UnlockScreenController = "UnlockScreenController";          // UI.EndingScreens
        internal const string Show = "Show";                                              // UnlockScreenController (UnlockedThisRun)
        internal const string UnlockScreenGuilds = "UnlockScreenGuilds";                  // UnlockScreenController property, List<UnlockScreenGuild>
        internal const string VictoryScreenGuildProgress = "VictoryScreenGuildProgress";  // UI.EndingScreens
        internal const string VictoryProgressInit = "Init";                               // VictoryScreenGuildProgress (GamePieceCategory)
        internal const string VictoryProgressAddXp = "AddXP";                             // VictoryScreenGuildProgress, IEnumerator
        internal const string VictoryGuildField = "_guild";                               // VictoryScreenGuildProgress field
        internal const string ScreenGuild = "Guild";                                      // UnlockScreenGuild field, GamePieceCategory
        internal const string ScreenGuildName = "_guildName";                             // UnlockScreenGuild field, TextMeshProUGUI
        internal const string ScreenGuildProgress = "_guildProgress";                     // UnlockScreenGuild field, TextMeshProUGUI (XP text)
        internal const string ScreenGuildLevel = "_guildLevel";                           // UnlockScreenGuild and VictoryScreenGuildProgress field, TextMeshProUGUI
        internal const string LevelAsString = "GetCurrentLevelAsString";                  // UnlockState.GuildUnlockState (int) -> string
        internal const string SyncLevelUpBlocksAndText = "SyncLevelUpBlocksAndText";      // UnlockScreenGuild (GuildUnlockState)
        internal const string ScreenProgressSlider = "_progressSlider";                   // UnlockScreenGuild field, Slider (XP)
        internal const string ScreenUnlockCondition = "_unlockConditionText";             // UnlockScreenGuild field, TextMeshProUGUI
        internal const string ScreenUnlockSlider = "_unlockProgressSlider";               // UnlockScreenGuild field, Slider
        internal const string ToggleState = "ToggleState";                                // UnlockScreenGuild (int): 0 unlocked, 1 locked
        internal const string Initialize = "Initialize";                                  // UnlockScreenGuild (GuildUnlockConfig, GuildUnlockState)
        internal const string UpdateLevelAndXp = "UpdateLevelAndXp";                      // UnlockScreenGuild (GuildUnlockState, UnlockedThisRun)
        internal const string VictoriesState = "VictoriesState";               // Progression
        internal const string UnlockState = "UnlockState";                     // Progression
        internal const string GamePieceCategory = "GamePieceCategory";         // Entities
        internal const string GameController = "GameController";
        internal const string MilestoneManager = "MilestoneManager";           // GameState
        internal const string BuildingPool = "BuildingPool";                   // GameState
        internal const string CouncilQuest = "CouncilQuest";                   // Quests
        internal const string AchievementsHandler = "AchievementsHandler";     // External
        internal const string ShopSingle = "ShopSingle";                       // UI.Shop
        internal const string StartingSelectionPanel = "StartingSelectionPanel";

        // ---- unlock predicates (UnlockStateController, all `bool M(enum)` instance methods) ----
        internal const string IsBuildingUnlocked = "IsBuildingUnlocked";
        internal const string IsHeirloomUnlocked = "IsHeirloomUnlocked";
        internal const string IsMechanicUnlocked = "IsMechanicUnlocked";
        internal const string IsCharacterUnlocked = "IsCharacterUnlocked";
        internal const string IsGuildUnlocked = "IsGuildUnlocked";
        internal const string IsGameTagUnlocked = "IsGameTagUnlocked";

        // ---- vanilla progression, suppressed while AP is authoritative (DESIGN 11.4) ----
        internal const string AddXp = "AddXp";                                           // UnlockStateController
        internal const string AddUnlockValue = "AddUnlockValue";                         // UnlockStateController
        internal const string AddAccumulatedUnlockProgress = "AddAccumulatedUnlockProgress"; // UnlockStateController
        internal const string AddToUnlockTargetValue = "AddToUnlockTargetValue";         // UnlockState
        internal const string AddToUnlockedMidRun = "AddToUnlockedMidRun";               // GameController

        // ---- rank ladder ----
        internal const string GetHighestAccessibleRank = "get_HighestAccessibleRank";    // VictoriesState
        internal const string AddVictory = "AddVictory";                                 // VictoriesState

        // ---- run events ----
        internal const string CompleteCurrentMilestone = "CompleteCurrentMilestone";     // MilestoneManager
        internal const string CompleteQuest = "CompleteQuest";                           // CouncilQuest
        internal const string SelectStartingCategories = "SelectStartingCategories";     // GameController
        internal const string PressLeftRankArrow = "PressLeftRankArrow";                 // StartingSelectionPanel
        internal const string PressRightRankArrow = "PressRightRankArrow";               // StartingSelectionPanel

        // ---- achievements, neutered (DESIGN 15) ----
        internal const string EvaluateAchievements = "EvaluateAchievements";             // AchievementsHandler
        internal const string Achieve = "Achieve";                                       // AchievementsHandler

        // ---- guild unlock tracks: the item taxonomy, read at runtime (DESIGN 11.3) ----
        internal const string GetUnlockConfigForGuild = "GetUnlockConfigForGuild";       // UnlockStateController
        internal const string GetUnlocksForLevel = "GetUnlocksForLevel";                 // GuildUnlockConfig
        internal const string MaxLevel = "MaxLevel";                                     // GuildUnlockConfig
        internal const string TagUnlocks = "TagUnlocks";                                 // GuildUnlock
        internal const string StartingBuildings = "StartingBuildings";                     // GuildUnlockConfig
        internal const string StartingHeirlooms = "StartingHeirlooms";                     // GuildUnlockConfig
        internal const string TagsToUnlockInvisibly = "TagsToUnlockInvisibly";             // GuildUnlockConfig
        internal const string StartingMechanics = "StartingMechanics";                     // GuildUnlockConfig, List<GameMechanicUnlock>
        internal const string StartingCharacters = "StartingCharacters";                   // GuildUnlockConfig, List<CouncilCharacter>

        // ---- draft pool (DESIGN 16.2: a content grant must refresh the pool) ----
        internal const string RefreshPool = "RefreshPool";                               // BuildingPool

        // ---- members read for context, never patched ----
        internal const string QuestType = "Type";                                       // CouncilQuest
        internal const string CurrentMilestone = "CurrentMilestone";                     // MilestoneManager
        internal const string CurrentMilestoneIndex = "CurrentMilestoneIndex";           // MilestoneManager
        internal const string Milestones = "Milestones";                                  // MilestoneManager
        internal const string StartCurrentMilestone = "StartCurrentMilestone";            // MilestoneManager
        internal const string ChangeScore = "ChangeScore";                              // ScoreController
        internal const string ScoreController = "ScoreController";                       // GameState
        internal const string ShopManager = "ShopManager";                               // GameState
        internal const string DebugShowShop = "DebugShowShop";                            // ShopManager
        internal const string ShopPanel = "ShopPanel";                                   // UI
        internal const string Populate = "Populate";                                      // UI.ShopPanel
        internal const string PressRefreshButton = "PressRefreshButton";                  // UI.ShopPanel
        internal const string FirstShop = "FirstShop";                                    // UI.ShopPanel
        internal const string CreateShopSingle = "CreateShopSingle";                       // UI.ShopPanel
        internal const string StateSaver = "StateSaver";                                  // IO, static class
        internal const string GetSavePath = "get_PATH";                                   // StateSaver, private static string
        internal const string LoadSavedUnlockState = "LoadSavedUnlockState";              // StateSaver (UnlockState blank)
        internal const string HasSavedUnlockState = "HasSavedUnlockState";                // StateSaver, static bool
        internal const string TutorialState = "TutorialState";                            // UnlockState property
        internal const string DebugUnlockAll = "DebugUnlockAll";                          // TutorialState
        internal const string OverallStatsTracker = "OverallStatsTracker";                // UnlockState property
        internal const string SetHasPlayedAtLeastOnce = "SetHasPlayedAtLeastOnce";        // OverallStatsTracker
        internal const string RunsStarted = "RunsStarted";                                // OverallStatsTracker, int, private set
        internal const string ChangeRerolls = "ChangeRerolls";                            // ScoreController (int, GamePiece, bool)
        internal const string ChangeRemoves = "ChangeRemoves";                            // ScoreController (int, GamePiece, bool)
        internal const string ChangeDismisses = "ChangeDismisses";                        // ScoreController (int)
        internal const string QuestReward = "QuestReward";                                // Quests
        internal const string RewardType = "RewardType";                                  // QuestReward field, CouncilQuestRewardType
        internal const string RewardAmount = "RewardAmount";                              // QuestReward field, int
        internal const string SmallGoldReward = "SmallGold";                              // CouncilQuestRewardType
        internal const string SkipBuildingPanel = "SkipBuildingPanel";                    // UI
        internal const string ShouldShow = "ShouldShow";                                  // SkipBuildingPanel
        internal const string SkipObjectType = "_skipObjectType";                         // SkipBuildingPanel, NumberObjectType
        internal const string SpecialConsumablesPurchaseButton = "SpecialConsumablesPurchaseButton"; // UI.Shop
        internal const string ShopButtonItemType = "_itemType";                           // SpecialConsumablesPurchaseButton, GameItemType
        internal const string Press = "Press";                                            // SpecialConsumablesPurchaseButton
        internal const string HeirloomsPanel = "HeirloomsPanel";                          // UI
        internal const string BuildingBehaviourBase = "_BuildingBehaviour";               // Entities.BuildingBehaviours
        internal const string HousePlotBehaviour = "HousePlot";                           // _House : _BuildingBehaviour, hardcodes the Starter rule
        internal const string CanAddToDraftingPool = "CanAddToDraftingPool";              // _BuildingBehaviour, virtual
        internal const string BehaviourData = "_data";                                    // _BuildingBehaviour field, BuildingData
        internal const string GameTagProperty = "GameTag";                                // _BaseData property
        internal const string DraftGroup = "DraftGroup";                                  // BuildingData property, BuildingDraftGroup
        internal const string AddHeirloom = "AddHeirloom";                                // HeirloomsPanel (GameTag, TargetCategoryRandomizer)
        internal const string PackOpeningQueue = "PackOpeningQueue";                      // UI.Shop
        internal const string AddPackToQueue = "AddPackToQueue";                          // PackOpeningQueue (Pack)
        internal const string PackDataField = "_packData";                                // Pack field, PackData
        internal const string PackConfiguration = "_packConfiguration";                   // PackData field, PackConfiguration
        internal const string RunCharacterVotesBehaviourOnEquip = "RunCharacterVotesBehaviourOnEquip"; // CouncilFavour, private
        internal const string ConsumablesPanel = "ConsumablesPanel";                      // UI
        internal const string StartingSlotCount = "_startingSlotCount";                   // both panels, readonly int
        internal const string UnityStart = "Start";                                       // both panels, reads _startingSlotCount
        internal const string AddHeirloomSlot = "AddSlot";                                // HeirloomsPanel
        internal const string CreateConsumableSlot = "CreateConsumableSlot";              // ConsumablesPanel (bool forceRebuild)
        internal const string PackManager = "PackManager";                                // GameState.Packs
        internal const string GetRandomShopPack = "GetRandomShopPack";                    // PackManager
        internal const string GetRandomShopSkipPack = "GetRandomShopSkipPack";            // PackManager
        internal const string GetRandomQuestRewardPackSmall = "GetRandomQuestRewardPackSmall"; // PackManager
        internal const string GetRandomQuestRewardPackMed = "GetRandomQuestRewardPackMed";     // PackManager
        internal const string GetRandomQuestRewardPackBig = "GetRandomQuestRewardPackBig";     // PackManager
        internal const string AddPack = "AddPack";                                        // PackManager (ref ChooseBag, PackConfiguration)
        internal const string PackType = "PackType";                                      // PackConfiguration, GameItemType
        internal const string PackContentsType = "ContentsType";                          // PackConfiguration, GameItemType
        internal const string PackSpecificRarities = "SpecificRarities";                  // PackConfiguration, Rarity[]
        internal const string ShopNumIndividuals = "numIndividuals";                      // ShopConfig
        internal const string ShopNumPacks = "numPacks";                                  // ShopConfig
        internal const string ShopVisitsReq = "visitsReq";                                // ShopConfig
        internal const string EndlessIndex = "EndlessIndex";                              // MilestoneManager, int
        internal const string CompleteMilestoneRoutine = "_completeCurrentMilestoneRoutine"; // MilestoneManager, IEnumerator
        internal const string CouncilQuestController = "CouncilQuestController";          // Quests
        internal const string GenerateQuests = "GenerateQuests";                          // CouncilQuestController (GameTag[], int[])
        internal const string GenerateInitialFavourQuests = "GenerateInitialFavourQuests"; // CouncilQuestController (GameTag[])
        internal const string PossibleQuests = "_possibleQuests";                         // CouncilQuestController field, List<CouncilQuestData>
        internal const string CouncilQuestTypeProperty = "CouncilQuestType";              // CouncilQuestData property
        internal const string CreateBuilding = "CreateBuilding";                          // CouncilQuestController (Building), every placement
        internal const string Bookshelf = "Bookshelf";                                    // Entities.ItemBehaviours
        internal const string JewelleryBox = "JewelleryBox";                              // Entities.ItemBehaviours
        internal const string Trigger = "Trigger";                                        // _ItemBehaviour (.., .., .., TriggerType, ..)
        internal const string BookshelfPanel = "BookshelfPanel";                          // HeirloomsPanel property
        internal const string JewelleryBoxPanel = "JewelryBoxPanel";                      // HeirloomsPanel property (game spelling)
        internal const string CouncilFavour = "CouncilFavour";                            // GameState
        internal const string RefreshSpecialConsumablesUI = "RefreshSpecialConsumablesUI"; // ConsumablesPanel (bool, bool, bool)
        internal const string RerollsButton = "_rerollsButton";                           // ConsumablesPanel field
        internal const string RemovesButton = "_removesButton";                           // ConsumablesPanel field
        internal const string DismissesButton = "_dismissesButton";                       // ConsumablesPanel field
        internal const string ConsumablesDivider = "_divider";                            // ConsumablesPanel field, GameObject
        internal const string ChangeRewinds = "ChangeRewinds";                            // ScoreController (int)
        internal const string Rewinds = "Rewinds";                                        // ScoreController, int
        internal const string SceneOrchestrator = "SceneOrchestrator";                    // Shared
        internal const string SavedGame = "SavedGame";                                    // SceneOrchestrator, null for a new run
        internal const string InteractionController = "InteractionController";            // Interaction
        internal const string CurrentInteractionState = "CurrentInteractionState";        // InteractionController
        internal const string SelectingBuilding = "SelectingBuilding";                    // the idle "pick a building" state
        internal const string ScorePanel = "ScorePanel";                                  // UI
        internal const string UpdateGoalText = "UpdateGoalText";                          // ScorePanel (bool useTypewriter)
        internal const string AddExtraWeek = "AddExtraWeek";                              // GameController
        internal const string AddConsumable = "AddConsumable";                            // ConsumablesPanel (GameTag, int)
        internal const string GetSpellSingle = "GetSpellSingle";                          // ConsumablesPool (GameTag[])
        internal const string GetBuildingSupplySingle = "GetBuildingSupplySingle";        // ConsumablesPool (GameTag[])
        internal const string GetPaintRoll = "GetPaintRoll";                              // ConsumablesPool (int, GameTag[])
        internal const string ConsumablesPool = "ConsumablesPool";                        // GameState, SerializedMonoSingleton
        internal const string GetAllUnlockedCharacters = "get_GetAllUnlockedCharacters";  // UnlockStateController, HashSet<CouncilCharacter>
        internal const string GetVotesFor = "GetVotesFor";                                // CouncilFavour (CouncilCharacter)
        internal const string GamePieceDataHolder = "GamePieceDataHolder";                // ScriptableObjectSingleton
        internal const string GetCouncilDataFor = "GetCouncilDataFor";                    // GamePieceDataHolder (CouncilCharacter)
        internal const string EffectStrings = "EffectStrings";                            // CouncilCharacterData, List<LocalizedString>
        internal const string AddVoteFor = "AddVoteFor";                                  // CouncilFavour (CouncilCharacter)
        internal const string ShopRefreshButton = "_refreshButton";                       // ShopPanel field, Button
        internal const string AudioController = "AudioController";                        // Audio
        internal const string PlaySound = "PlaySound";                                    // AudioController (EffectSoundBank)
        internal const string LockedGainSound = "StatDown";                               // AudioController property, EffectSoundBank
        internal const string CategoryBanner = "CategoryBanner";                          // UI.StartingSelectScreen
        internal const string SetUpUnlocksSlider = "SetUpUnlocksSlider";                  // CategoryBanner (float, int); UnlockScreenGuild (float, int, bool)
        internal const string Money = "Money";                                            // ScoreController

        // Checks batch, rows 91-94 (2026-12-12).
        internal const string MapController = "MapController";                            // Environment
        internal const string Grid = "Grid";                                              // MapController, Grid<Tile> (enumerable)
        internal const string TileBuilding = "Building";                                  // Tile
        internal const string CantBuildOn = "CantBuildOn";                                // Tile
        internal const string Tag = "Tag";                                                // Building
        internal const string BuildingBehaviours = "BuildingBehaviours";                  // static Instance
        internal const string Instance = "Instance";
        internal const string GetBehaviourFor = "GetBehaviourFor";                        // BuildingBehaviours (GameTag)
        internal const string GetBehaviourMajorCategory = "GetBehaviourMajorCategory";    // _BuildingBehaviour (GamePiece)
        internal const string IsUnlocked = "IsUnlocked";                                  // _BuildingBehaviour ()
        internal const string AllInPool = "_allInPool";                                   // BuildingPool, HashSet<GameTag>
        internal const string Dismissed = "_dismissed";                                   // BuildingPool, HashSet<GameTag>
        internal const string DismissTag = "DismissTag";                                  // BuildingPool (GameTag)
        internal const string TriggerQueue = "TriggerQueue";                              // GameState
        internal const string ExecuteNextTrigger = "ExecuteNextTrigger";                  // TriggerQueue (TriggerData) -> float
        internal const string ScoringTriggerCounter = "_scoringTriggerCounter";           // TriggerQueue, int, reset per Run
        internal const string TriggersCompleted = "TriggersCompleted";                    // GameController (bool)
        internal const string TriggerController = "TriggerController";                    // GameState
        internal const string AddOnBuiltTrigger = "AddOnBuiltTrigger";                    // TriggerController (Building, GamePiece, bool)
        internal const string GetBlueprintSingle = "GetBlueprintSingle";                  // ConsumablesPool (GameTag[])
        internal const string ItemPool = "ItemPool";                                      // GameState
        internal const string GetSingleRoll = "GetSingleRoll";                            // ItemPool (bool, GameTag[])
        internal const string RandomTargetHeirloomTags = "RandomTargetHeirloomTags";      // static GameTagExtensions
        internal const string GameTagExtensions = "GameTagExtensions";
        internal const string GetFirstAvailableSlot = "GetFirstAvailableSlot";            // HeirloomsPanel ()
        internal const string ProcessReward = "ProcessReward";                            // QuestReward (Vector3, bool) -> bool
        internal const string Description = "Description";                                // QuestReward (bool, bool)
        internal const string CouncilQuestOptionButton = "CouncilQuestOptionButton";      // UI.Quests: one request in the selection
        internal const string RequestCardInit = "Init";                                   // CouncilQuestOptionButton (CouncilQuest, CouncilCharacter)
        internal const string RequestCardIcon = "_characterIcon";                         // CouncilQuestOptionButton field, Image
        internal const string CouncilCharacterHover = "CouncilCharacterHover";            // UI.CouncilRoomScreen: one portrait
        internal const string PortraitInit = "Init";                                      // CouncilCharacterHover (CouncilCharacter)
        internal const string PortraitImage = "Image";                                    // CouncilCharacterHover field, Image
        internal const string SetBannerMode = "SetBannerMode";                            // CategoryBanner (BannerMode), set whenever guild select opens
        internal const string BannerImage = "_mainBanner";                                // CategoryBanner field, Image
        internal const string BannerCategory = "Category";                                // CategoryBanner property, GamePieceCategory
        internal const string Victories = "Victories";                                    // UnlockStateController property, VictoriesState
        internal const string ManuallySave = "ManuallySave";                              // UnlockStateController (): writes Unlocks.save
        internal const string ClaimReward = "ClaimReward";                                // CouncilQuest (Vector3, bool) -> bool, false if refused for want of a slot
        internal const string SkipReward = "SkipReward";                                  // CouncilQuest ()
        internal const string VoteReward = "VoteReward";                                  // QuestReward, GameTag field: the favour paid on top
        internal const string RewardTag = "RewardTag";                                    // QuestReward, GameTag field: the favour itself on a favour request
        internal const string RewardClaimed = "RewardClaimed";                            // QuestReward, bool field
        internal const string RewardPackData = "RewardPackData";                          // QuestReward, PackData field
        internal const string StringProcessor = "StringProcessor";                        // Entities.Data
        internal const string GetProcessedString = "GetProcessedString";                  // static, 10 parameters
        internal const string StringLookup = "StringLookup";                              // Interaction, static Instance
        internal const string QuestRewardPrepend = "QuestRewardIfSuccessfulPrepend";      // StringLookup, LocalizedString
        internal const string GetText = "GetText";                                        // LocalizedString ()
        internal const string CouncilQuestRewardType = "CouncilQuestRewardType";          // Quests enum
        internal const string Multiplier = "Multiplier";                                  // GamePiece, float
        internal const string Enchant = "Enchant";                                        // ScoreController, float (shown as x(1 + Enchant))
        internal const string Score = "Score";                                            // ScoreController, long: this milestone's score
        internal const string ChangeEnchantment = "ChangeEnchantment";                    // ScoreController (float)
        internal const string ChangeMoney = "ChangeMoney";                                // ScoreController
        internal const string CitySize = "CitySize";                                     // Milestone
        internal const string CurrentlySelectedRank = "_currentlySelectedRank";          // StartingSelectionPanel

        // Shop cache card, row 110 (2026-12-13).
        internal const string ShopItem = "ShopItem";                                      // UI.Shop, beside every ShopSingle
        internal const string ShopItemName = "_name";                                     // ShopItem, string
        internal const string ShopItemDesc = "_desc";                                     // ShopItem, string
        internal const string ShopItemType = "_type";                                     // ShopItem, GameItemType
        internal const string ShopItemCategory = "_shopItemCategory";                     // ShopItem, GamePieceCategory
        internal const string ShopItemRarity = "_rarity";                                 // ShopItem, Rarity
        internal const string ShopItemTag = "_tag";                                       // ShopItem, GameTag
        internal const string ShopItemCategories = "_containedCategories";                // ShopItem, HashSet<GamePieceCategory>
        internal const string ShopItemRarities = "_containedRarities";                    // ShopItem, HashSet<Rarity>
        internal const string ShopItemExtraInfo = "_extraInfoPanels";                     // ShopItem, List<GameItemType>
        internal const string ShopItemTiles = "_canBeBuiltOn";                            // ShopItem, HashSet<TileType>
        internal const string ShopItemRandomTargets = "_randomTargetCategories";          // ShopItem, GamePieceCategory[]
        internal const string ShopItemCantActivate = "_cantBeActivated";                  // ShopItem, bool
        internal const string ShopItemCanBuy = "_canBuy";                                 // ShopItem, Func<bool>
        internal const string ShopItemOnBuy = "_onBuy";                                   // ShopItem, Action, run after the gold is taken
        internal const string ShopItemPriceTag = "_priceTag";                             // ShopItem, PriceTag
        internal const string SetPrice = "SetPrice";                                      // PriceTag (int, bool canBeDiscounted)
        internal const string ShopExterior = "Exterior";                                  // ShopPanel field, ShopExterior
        internal const string ShopExteriorIsShown = "IsShown";                            // ShopExterior: still outside, with the enter and skip buttons
        internal const string ShopSingleData = "_data";                                   // ShopSingle, _BaseData
        internal const string ShopSingleName = "_name";                                   // ShopSingle, TextMeshProUGUI
        internal const string ShopSingleIcon = "_icon";                                   // ShopSingle, Image
        internal const string ShopSinglePlacementCount = "_placementCount";               // ShopSingle, BuildingPlacementCount
        internal const string PlacementCountParent = "_placementCountParent";             // BuildingPlacementCount, GameObject

        // Rows 128-130 (2026-12-13).
        internal const string OnPointerClick = "OnPointerClick";                          // ShopItem, buys the card
        internal const string ShopItemAlreadyBought = "_alreadyBought";                   // ShopItem, bool
        internal const string Price = "Price";                                            // PriceTag, int, after any discount
        internal const string GetCurrentConsumables = "GetCurrentConsumables";            // ConsumablesPanel ()
        internal const string IsBlueprint = "IsBlueprint";                                // Consumable, bool
        internal const string PlacementCount = "PlacementCount";                          // Consumable, int: charges left
        internal const string Range = "Range";                                            // Building, int

        // Progress readings, row 127 (2026-12-13).
        internal const string RunHasBeenStarted = "RunHasBeenStarted";                    // GameController, bool
        internal const string GuildCategories = "_guildCategories";                       // GameController, List<GamePieceCategory>
        internal const string CurrentRank = "CurrentRank";                                // GameController, ProgressionRank
        internal const string ScoreRequired = "ScoreRequired";                            // GameController, long
        internal const string CurrentQuests = "_currentQuests";                           // CouncilQuestController, List<CouncilQuest>
        internal const string TargetAmountRemaining = "TargetAmountRemaining";            // CouncilQuest, int
        internal const string PanelItems = "_items";                                      // ExtraItemHeirloomPanel, List<ItemHeirloom>
        internal const string PanelSlots = "_slots";                                      // ExtraItemHeirloomPanel, List<UiObjectSlot>
        internal const string Items = "Items";                                            // ItemHeirloomController, List<ItemHeirloom>
        internal const string SellPrice = "SellPrice";                                    // ItemHeirloom, int
        internal const string MilestoneScoreTally = "MilestoneScoreTally";                // UI.MilestoneScreen
        internal const string MilestoneScores = "MilestoneScores";                        // MilestoneScoreTally, Dictionary<CitySize, int>
        internal const string QueueIsRunning = "IsRunning";                               // TriggerQueue, bool

        // Rows 101, 105 and 112-126 (2026-12-13).
        internal const string ItemHeirloomController = "ItemHeirloomController";          // Entities
        internal const string ItemsIncludingExtraHeirloomPanels = "ItemsIncludingExtraHeirloomPanels"; // ItemHeirloomController, List<ItemHeirloom>
        internal const string Furniture = "Furniture";                                    // Entities.ItemBehaviours
        internal const string GetMoneyParam = "GetMoneyParam";                            // _GamePieceBehaviour ()
        internal const string Buildings = "Buildings";                                    // BuildingController
        internal const string QuestGiver = "QuestGiver";                                  // CouncilQuest field, CouncilCharacter
        internal const string GetFavourSingle = "GetFavourSingle";                        // ConsumablesPool (GameTag[])
        internal const string Shopping = "Shopping";                                      // the interaction state while in the shop
        internal const string WeeksSoFar = "WeeksSoFar";                                  // GameController, int: turns used this milestone
        internal const string Categories = "Categories";                                  // GamePiece, HashSet<GamePieceCategory>
        internal const string BuildingController = "BuildingController";                  // Entities
        internal const string InsideWallsCount = "InsideWallsCount";                      // BuildingController, int
        internal const string InsidePalisades = "_insidePalisades";                       // BuildingController, HashSet<Tile>
        internal const string BuildingExtensions = "BuildingExtensions";                  // static
        internal const string GetAdjacentTiles = "GetAdjacentTiles";                      // BuildingExtensions (Building)
    }

    /// <summary>
    /// Runtime resolution of <see cref="Symbols"/>: type lookup, method lookup, member reads and
    /// the handful of game operations the client performs. Every entry point swallows and logs
    /// its own failures, because these are called from Harmony patches where an escaping
    /// exception takes the whole feature group with it.
    /// </summary>
    internal static class GameApi
    {
        /// <summary>AP game name; must match the world's <c>game</c> string exactly.</summary>
        internal const string GameName = "Combolands";

        /// <summary>
        /// GameTag ids below this are buildings (and the low-id nature/crop tags); ids at or above
        /// it are heirlooms. Measured from a real save: buildings 1-268, heirlooms 500-639.
        /// </summary>
        internal const int HeirloomTagMinId = 500;

        const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic |
                                        BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        static readonly Dictionary<string, Type> Types = new Dictionary<string, Type>();
        static readonly HashSet<string> MissingTypes = new HashSet<string>();
        static readonly Dictionary<Type, object> Singletons = new Dictionary<Type, object>();
        static readonly Dictionary<string, GuildTrack> GuildTracks = new Dictionary<string, GuildTrack>();

        // ---- type and method lookup ----

        internal static Type FindType(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            Type cached;
            if (Types.TryGetValue(name, out cached)) return cached;
            if (MissingTypes.Contains(name)) return null;

            Type found = ScanForType(name);
            if (found == null)
            {
                MissingTypes.Add(name);
                Log.Warn("Combolands type '" + name + "' not found; features that need it stay vanilla.");
            }
            else
            {
                Types[name] = found;
            }
            return found;
        }

        static Type ScanForType(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException e)
                {
                    types = e.Types;
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (var type in types)
                {
                    if (type == null) continue;
                    if (type.Name == name || type.FullName == name) return type;
                }
            }
            return null;
        }

        internal static MethodInfo FindMethod(Type type, string name, int parameterCount = -1)
        {
            if (type == null || string.IsNullOrEmpty(name)) return null;

            for (var current = type; current != null; current = current.BaseType)
            {
                MethodInfo[] methods;
                try
                {
                    methods = current.GetMethods(AllMembers);
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (var method in methods)
                {
                    if (method.Name != name) continue;
                    if (parameterCount >= 0 && method.GetParameters().Length != parameterCount) continue;
                    return method;
                }
            }
            return null;
        }

        /// <summary>
        /// Resolve every overload of <paramref name="methodName"/> for a Harmony patch class.
        /// Throws (caught by <see cref="PatchGroup"/>) with an actionable message when the symbol
        /// has moved, rather than letting Harmony fail with an opaque patch exception.
        /// </summary>
        internal static IEnumerable<MethodBase> Require(string typeName, string methodName)
        {
            var type = FindType(typeName);
            if (type == null)
            {
                throw new MissingMemberException("Combolands type '" + typeName + "' not found (needed for " +
                                                 typeName + "." + methodName + "). Check Symbols and DESIGN/README.");
            }

            var found = new List<MethodBase>();
            for (var current = type; current != null; current = current.BaseType)
            {
                MethodInfo[] methods;
                try
                {
                    methods = current.GetMethods(AllMembers);
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (var method in methods)
                {
                    // Abstract declarations have no body to patch (Harmony fails with an IL compile error).
                    if (method.Name == methodName && !method.IsAbstract && !found.Contains(method)) found.Add(method);
                }
            }

            if (found.Count == 0)
            {
                throw new MissingMemberException("Combolands method '" + typeName + "." + methodName +
                                                 "' not found. Check Symbols and DESIGN/README.");
            }
            return found;
        }

        // ---- member access ----

        internal static object Member(object instance, string name)
        {
            if (instance == null || string.IsNullOrEmpty(name)) return null;
            return MemberOnType(instance.GetType(), instance, name);
        }

        /// <summary>
        /// A building's draft group ("Starter", "Secondary", "Default", ...), or null if the game cannot
        /// say yet. Early milestones only draft Starter (then Secondary) buildings.
        /// </summary>
        internal static string GetBuildingDraftGroup(int tagId)
        {
            var behaviours = StaticMember("BuildingBehaviours", "Instance");
            var tagType = FindType("GameTag");
            if (behaviours == null || tagType == null) return null;
            var method = FindMethod(behaviours.GetType(), "GetBehaviourFor", 1);
            var behaviour = Invoke(method, behaviours, Enum.ToObject(tagType, tagId));
            var group = Member(Member(behaviour, "_data"), "DraftGroup");
            return group == null ? null : group.ToString();
        }

        internal static object StaticMember(string typeName, string name)
        {
            var type = FindType(typeName);
            if (type == null || string.IsNullOrEmpty(name)) return null;
            return MemberOnType(type, null, name);
        }

        static object MemberOnType(Type type, object instance, string name)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                try
                {
                    var field = current.GetField(name, AllMembers);
                    if (field != null) return field.GetValue(instance);

                    var property = current.GetProperty(name, AllMembers);
                    if (property != null && property.GetIndexParameters().Length == 0) return property.GetValue(instance, null);
                }
                catch (Exception)
                {
                    return null;
                }
            }
            return null;
        }

        /// <summary>Enum member name, or ToString() for anything else. Null-safe.</summary>
        internal static string NameOf(object value)
        {
            if (value == null) return null;
            try
            {
                return value.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Numeric value of an enum/integral, tolerating boxed enums. Never parses strings.</summary>
        internal static bool TryInt(object value, out int result)
        {
            result = 0;
            if (value == null) return false;
            if (value is int) { result = (int)value; return true; }
            if (value is string) return false;
            if (!(value is IConvertible)) return false;

            try
            {
                result = Convert.ToInt32(value);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static object MakeEnum(string typeName, string memberName)
        {
            var type = FindType(typeName);
            if (type == null || string.IsNullOrEmpty(memberName)) return null;

            try
            {
                return Enum.Parse(type, memberName, false);
            }
            catch (Exception)
            {
                Log.Once("enum:" + typeName + "." + memberName,
                    "'" + memberName + "' is not a member of " + typeName + "; the grant that needs it is ignored.");
                return null;
            }
        }

        internal static object Invoke(MethodBase method, object instance, params object[] args)
        {
            if (method == null) return null;

            try
            {
                return method.Invoke(instance, args);
            }
            catch (TargetInvocationException e)
            {
                var inner = e.InnerException ?? e;
                Log.Once("invoke:" + method.Name, "Combolands " + method.DeclaringType.Name + "." + method.Name +
                                                  " threw: " + inner.Message);
                return null;
            }
            catch (Exception e)
            {
                Log.Once("invoke:" + method.Name, "Combolands " + method.DeclaringType.Name + "." + method.Name +
                                                  " could not be called: " + e.Message);
                return null;
            }
        }

        // ---- scene singletons ----

        /// <summary>
        /// Find a game singleton: a scene component first, then the usual static instance members.
        /// Results are cached but revalidated, because the game rebuilds scene singletons on every
        /// scene load (SCOUTING trap 1).
        /// </summary>
        internal static object FindSingleton(string typeName)
        {
            var type = FindType(typeName);
            if (type == null) return null;

            object cached;
            if (Singletons.TryGetValue(type, out cached) && IsAlive(cached)) return cached;

            object found = null;
            if (typeof(UnityEngine.Object).IsAssignableFrom(type))
            {
                try
                {
#pragma warning disable 618 // FindObjectOfType is obsolete in Unity 6; its replacement only exists from 2022.2, and this must compile against both.
                    found = UnityEngine.Object.FindObjectOfType(type);
#pragma warning restore 618
                }
                catch (Exception e)
                {
                    Log.Once("find:" + typeName, "FindObjectOfType(" + typeName + ") failed: " + e.Message);
                }
            }

            if (found == null)
            {
                var names = new[] { "Instance", "instance", "_instance", "Current", "I" };
                for (var i = 0; i < names.Length && found == null; i++)
                {
                    found = MemberOnType(type, null, names[i]);
                }
            }

            if (found != null) Singletons[type] = found;
            else Log.Once("singleton:" + typeName, "no live instance of " + typeName + " found yet.");
            return found;
        }

        static bool IsAlive(object candidate)
        {
            if (candidate == null) return false;
            var unityObject = candidate as UnityEngine.Object;
            return unityObject == null || unityObject != null;
        }

        /// <summary>Drop cached scene singletons and resolved guild tracks; call on every scene load.</summary>
        internal static void InvalidateSceneCache()
        {
            Singletons.Clear();
            GuildTracks.Clear();
        }

        // ---- guild unlock tracks (the item taxonomy, DESIGN 11.3) ----

        internal sealed class GuildTrack
        {
            internal object Config;
            internal int Count;
            internal bool ZeroBased;
            internal bool Valid;
        }

        internal static GuildTrack GetGuildTrack(string guildName)
        {
            GuildTrack track;
            if (GuildTracks.TryGetValue(guildName, out track)) return track;

            track = new GuildTrack();
            GuildTracks[guildName] = track;

            var controller = FindSingleton(Symbols.UnlockStateController);
            if (controller == null) return track;

            var category = MakeEnum(Symbols.GamePieceCategory, guildName);
            if (category == null) return track;

            var getConfig = FindMethod(controller.GetType(), Symbols.GetUnlockConfigForGuild, 1);
            var config = Invoke(getConfig, controller, category);
            if (config == null)
            {
                Log.Once("track:config:" + guildName, "no GuildUnlockConfig for guild '" + guildName + "'.");
                return track;
            }
            track.Config = config;

            int maxLevel;
            if (!TryInt(Member(config, Symbols.MaxLevel), out maxLevel) || maxLevel <= 0)
            {
                // Arcane and Rogues have no levels at all: they unlock whole.
                if (guildName != "Arcane" && guildName != "Rogues")
                {
                    Log.Once("track:max:" + guildName, "GuildUnlockConfig for '" + guildName + "' has no readable MaxLevel.");
                }
                return track;
            }

            var unlocks = FindMethod(config.GetType(), Symbols.GetUnlocksForLevel, 1);
            if (unlocks == null)
            {
                Log.Once("track:unlocks:" + guildName, "GuildUnlockConfig.GetUnlocksForLevel(int) not found.");
                return track;
            }

            // Level numbering is not knowable from metadata: probe the top of the track once.
            // If only maxLevel-1 yields unlocks, the track is 0-based. Either way it is `maxLevel`
            // levels long, so the tier split below is identical.
            track.Count = maxLevel;
            if (CountUnlocks(unlocks, config, maxLevel) > 0)
            {
                track.ZeroBased = false;
            }
            else if (maxLevel > 1 && CountUnlocks(unlocks, config, maxLevel - 1) > 0)
            {
                track.ZeroBased = true;
            }
            else
            {
                track.ZeroBased = false;
                Log.Warn("guild track '" + guildName + "' returned no unlocks at its top level; assuming 1-based levels.");
            }

            track.Valid = true;
            return track;
        }

        static int CountUnlocks(MethodInfo getUnlocks, object config, int level)
        {
            var list = Invoke(getUnlocks, config, level) as IEnumerable;
            if (list == null) return 0;

            var count = 0;
            foreach (var _ in list) count++;
            return count;
        }

        /// <summary>
        /// The tags vanilla would have unlocked at track position <paramref name="position"/>
        /// (0-based within the guild's own track), split into building and heirloom ids.
        /// </summary>
        internal static bool GetGuildLevelTags(string guildName, int position, List<int> buildingTagIds, List<int> heirloomTagIds)
        {
            buildingTagIds.Clear();
            heirloomTagIds.Clear();

            var track = GetGuildTrack(guildName);
            if (track == null || !track.Valid) return false;
            if (position < 0 || position >= track.Count) return false;

            var level = track.ZeroBased ? position : position + 1;
            var unlocks = FindMethod(track.Config.GetType(), Symbols.GetUnlocksForLevel, 1);
            var result = Invoke(unlocks, track.Config, level);
            if (result == null) return false;

            foreach (var entry in AsEnumerable(result))
            {
                if (entry == null) continue;

                // GuildUnlock wraps its tags; tolerate a bare GameTag too in case that changes.
                var tags = Member(entry, Symbols.TagUnlocks);
                foreach (var tag in AsEnumerable(tags ?? entry))
                {
                    int id;
                    if (!TryInt(tag, out id)) continue;
                    if (id >= HeirloomTagMinId) heirloomTagIds.Add(id);
                    else buildingTagIds.Add(id);
                }
            }
            return true;
        }

        /// <summary>
        /// Every guild name the AP gate can be asked about. Names are the stable identity; the
        /// GamePieceCategory ids behind them are sparse and must never be hardcoded (DESIGN 19.7).
        /// </summary>
        internal static readonly string[] AllGuildNames =
        {
            "Agricultural", "Civic", "Commercial", "Frontier", "Industrial",
            "Marine", "Martial", "Arcane", "Rogues", "Neutral",
        };

        /// <summary>Read a serialized tag list off a config object, split by the id-500 rule.</summary>
        internal static void ReadTagList(object config, string memberName, List<int> buildingTagIds, List<int> heirloomTagIds)
        {
            buildingTagIds.Clear();
            heirloomTagIds.Clear();
            if (config == null) return;

            foreach (var tag in AsEnumerable(Member(config, memberName)))
            {
                int id;
                if (!TryInt(tag, out id)) continue;
                if (id >= HeirloomTagMinId) heirloomTagIds.Add(id);
                else buildingTagIds.Add(id);
            }
        }

        /// <summary>Read an enum-list member (StartingMechanics, StartingCharacters) as enum names.</summary>
        internal static void ReadNameList(object config, string memberName, List<string> names)
        {
            names.Clear();
            if (config == null) return;

            foreach (var element in AsEnumerable(Member(config, memberName)))
            {
                var name = NameOf(element);
                if (!string.IsNullOrEmpty(name)) names.Add(name);
            }
        }

        /// <summary>StateSaver.HasSavedUnlockState(), which resolves through the (patched) save path.</summary>
        internal static bool HasSavedUnlockState()
        {
            var type = FindType(Symbols.StateSaver);
            if (type == null) return false;
            var method = type.GetMethod(Symbols.HasSavedUnlockState, AllMembers, null, Type.EmptyTypes, null);
            return method != null && (bool)method.Invoke(null, null);
        }

        /// <summary>Call an instance method by name and argument count; false if there is no such method.</summary>
        internal static bool InvokeByName(object instance, string methodName, params object[] args)
        {
            if (instance == null) return false;
            var count = args == null ? 0 : args.Length;
            foreach (var method in instance.GetType().GetMethods(AllMembers))
            {
                if (method.Name != methodName || method.IsStatic || method.GetParameters().Length != count) continue;
                method.Invoke(instance, args);
                return true;
            }
            Log.Once("invoke:" + methodName, instance.GetType().Name + "." + methodName + " not found.");
            return false;
        }

        /// <summary>Play one of the game's named sounds (an EffectSoundBank property on AudioController).</summary>
        internal static void PlaySound(string soundName)
        {
            try
            {
                var controller = FindSingleton(Symbols.AudioController);
                var bank = Member(controller, soundName);
                if (controller == null || bank == null) return;

                foreach (var method in controller.GetType().GetMethods(AllMembers))
                {
                    if (method.Name != Symbols.PlaySound) continue;
                    var parameters = method.GetParameters();
                    if (parameters.Length != 1 || !parameters[0].ParameterType.IsInstanceOfType(bank)) continue;
                    method.Invoke(controller, new[] { bank });
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Once("sound:" + soundName, "could not play sound '" + soundName + "': " + e.Message);
            }
        }

        internal static IEnumerable<object> AsEnumerable(object value)
        {
            if (value == null) yield break;

            var sequence = value as IEnumerable;
            if (sequence == null || value is string)
            {
                yield return value;
                yield break;
            }

            foreach (var element in sequence) yield return element;
        }

        // ---- game operations ----

        /// <summary>
        /// Rebuild the draft pool after a content grant (DESIGN 16.2). Uses BuildingPool.RefreshPool,
        /// which is the parameterless refresh; InitializePool(bool, GamePieceCategory[]) needs run
        /// arguments and is not something a grant should call.
        /// </summary>
        /// <summary>
        /// City size of the milestone at <paramref name="position"/> in MilestoneManager.Milestones.
        /// Index 0 is <c>Start</c> (CitySize 1), so the milestone completed when the index advances to
        /// N is the one at N-1. Reading the list is safer than assuming CitySize == index + 1.
        /// </summary>
        internal static bool TryMilestoneAt(int position, out int citySize, out string citySizeName)
        {
            citySize = -1;
            citySizeName = null;

            var manager = FindSingleton(Symbols.MilestoneManager);
            if (manager == null) return false;

            var i = 0;
            foreach (var milestone in AsEnumerable(Member(manager, Symbols.Milestones)))
            {
                if (i++ != position) continue;
                var size = Member(milestone, Symbols.CitySize);
                if (!TryInt(size, out citySize)) return false;
                citySizeName = NameOf(size);
                return true;
            }
            return false;
        }

        internal static int CurrentMilestoneIndex()
        {
            var manager = FindSingleton(Symbols.MilestoneManager);
            if (manager == null) return -1;
            int index;
            return TryInt(Member(manager, Symbols.CurrentMilestoneIndex), out index) ? index : -1;
        }

        /// <summary>Dev diagnostic: open the shop so the cache offer can be exercised.</summary>
        internal static bool OpenShop()
        {
            var manager = FindSingleton(Symbols.ShopManager);
            if (manager == null)
            {
                Log.Once("diag:shop", "no live ShopManager; start a run first.");
                return false;
            }

            var show = FindMethod(manager.GetType(), Symbols.DebugShowShop, -1);
            if (show == null)
            {
                Log.Once("diag:shop:missing", "ShopManager.DebugShowShop() not found.");
                return false;
            }

            Invoke(show, manager);
            Log.Info("diagnostics: opened the shop.");
            return true;
        }

        /// <summary>Dev diagnostic: hand out run gold so the cache purchase path can be exercised.</summary>
        internal static bool AddMoney(int amount)
        {
            var scorer = FindSingleton(Symbols.ScoreController);
            if (scorer == null)
            {
                Log.Once("money:scorer", "no live ScoreController; cannot change gold.");
                return false;
            }
            if (!ChangeMoney(scorer, amount)) return false;
            int now;
            Log.Info("diagnostics: gold +" + amount + " (now " + (TryGetMoney(out now) ? now.ToString() : "?") + ").");
            return true;
        }

        internal static bool TryGetMoney(out int money)
        {
            money = 0;
            var scorer = FindSingleton(Symbols.ScoreController);
            return scorer != null && TryInt(Member(scorer, Symbols.Money), out money);
        }

        /// <summary>
        /// <c>ScoreController.ChangeMoney(int delta, GamePiece source, bool withTrigger = true)</c>.
        /// Reflection does not fill optional parameters, so all three are passed; no source and no
        /// trigger, as the shop's own repair spend does.
        /// </summary>
        static bool ChangeMoney(object scorer, int delta)
        {
            var change = FindMethod(scorer.GetType(), Symbols.ChangeMoney, 3);
            if (change == null)
            {
                Log.Once("money:change", "ScoreController.ChangeMoney(int, GamePiece, bool) not found; cannot change gold.");
                return false;
            }
            Invoke(change, scorer, delta, null, false);
            return true;
        }

        /// <summary>Stable-ish identity for logging which object a patch actually received.</summary>
        internal static string IdentityOf(object instance)
        {
            var unity = instance as UnityEngine.Object;
            if (unity != null) return unity.GetInstanceID() + ":" + (unity.name ?? "");
            return instance == null ? "null" : instance.GetType().Name;
        }

        /// <summary>Dev diagnostic: finish the current milestone so a check can be produced on demand.</summary>
        internal static bool CompleteCurrentMilestone()
        {
            var manager = FindSingleton(Symbols.MilestoneManager);
            if (manager == null)
            {
                Log.Once("diag:milestone", "no live MilestoneManager; start a run first.");
                return false;
            }

            // The game's own completion, as a score win or the bribe button calls it: the milestone
            // screen, shop visit, council request and victory screen all follow. (An earlier note
            // called this a no-op; that was Patch_CompleteCurrentMilestone being unpatched.)
            var complete = FindMethod(manager.GetType(), Symbols.CompleteCurrentMilestone, 0);
            if (complete == null)
            {
                Log.Once("diag:milestone:missing", "MilestoneManager.CompleteCurrentMilestone() not found.");
                return false;
            }

            Invoke(complete, manager);
            Log.Info("diagnostics: completing milestone index " + CurrentMilestoneIndex() + ".");
            return true;
        }

        internal static bool RefreshDraftPool()
        {
            try
            {
                return RefreshDraftPoolCore();
            }
            catch (Exception e)
            {
                // Seen at run start: the pool object exists but is not built yet, so RefreshPool
                // dereferences null. That is a "not ready", not a failure — the pool is rebuilt
                // naturally at the next draft, so grants still appear. Do not retry in a loop.
                Log.Once("pool:notready", "draft pool not ready yet (" + e.Message +
                                          "); granted content will appear at the next draft instead of immediately.");
                return false;
            }
        }

        static bool RefreshDraftPoolCore()
        {
            var pool = FindSingleton(Symbols.BuildingPool);
            if (pool == null)
            {
                Log.InfoOnce("pool:missing", "BuildingPool not found; the draft pool picks up granted content " +
                                         "at its next build instead of immediately.");
                return false;
            }

            var refresh = FindMethod(pool.GetType(), Symbols.RefreshPool, 0);
            if (refresh == null)
            {
                Log.Once("pool:refresh", "BuildingPool.RefreshPool() not found; the draft pool picks up granted " +
                                         "content at its next build instead of immediately.");
                return false;
            }

            Invoke(refresh, pool);
            return true;
        }

        // ---- Harmony patch installation ----

        /// <summary>
        /// Patch one patch class, isolated. A failure here disables that group only: an exception
        /// escaping Awake (or PatchAll) is the documented trap that silently kills every later
        /// feature (SCOUTING trap 7).
        /// </summary>
        internal static bool PatchGroup(Harmony harmony, Type patchClass, string label)
        {
            try
            {
                // CreateClassProcessor rather than PatchAll(Type): the same per-class isolation, but
                // it exists in both Harmony 2 and the HarmonyX that BepInEx 5 ships.
                // A class without [HarmonyPatch] is skipped without an error, so check the result:
                // three shop hooks once sat inert for weeks behind a "patched" line.
                var patched = harmony.CreateClassProcessor(patchClass).Patch();
                if (patched == null || patched.Count == 0)
                {
                    Log.Error("patch group '" + label + "' patched nothing (missing [HarmonyPatch] on " +
                              patchClass.Name + "?); that feature is off for this session.");
                    return false;
                }
                Log.Info("patched: " + label);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("patch group '" + label + "' failed (" + e.GetType().Name + ": " + e.Message +
                          "); that feature is off for this session, everything else keeps running.");
                return false;
            }
        }
    }
}
