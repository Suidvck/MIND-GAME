namespace MindGame.Core
{
    public enum GamePhase
    {
        Boot = 0,
        CheckpointInvestigation = 1,
        LureSelection = 2,
        TransitioningToBackroom = 3,
        BackroomCombat = 4,
        GameOverWin = 5,
        GameOverLose = 6,
        TownExploration = 7,
        DialogueOverlay = 8,
        LureLeadingToAlley = 9,
        AlleyCombat = 10,
        MainMenu = 11,
        ChapterSelect = 12,
        IntroCutscene = 13,
        PlantingFakeIntel = 14,
        TheftQuickTimeEvent = 15,
        PolicePursuit = 16
    }

    public enum GameZone
    {
        Checkpoint = 0,
        Backroom = 1,
        TownDistrict = 2,
        BackAlley = 3
    }

    public enum NpcRole
    {
        Civilian = 0,
        Spy = 1
    }

    public enum AttentionState
    {
        LookingAtPlayer = 0,
        LookingAway = 1,
        Distracted = 2
    }

    public enum ShelfItemType
    {
        None = 0,
        Coffee = 1,
        Cigarette = 2,
        Newspaper = 3
    }

    public enum MindReadTier
    {
        Tier1Surface = 1,
        Tier2Personal = 2,
        Tier3Core = 3
    }

    public enum AttackSide
    {
        Center = 0,
        Left = 1,
        Right = 2
    }

    public enum CombatActionType
    {
        None = 0,
        LightAttack = 1,
        HeavyAttack = 2,
        ParryOrBlock = 3
    }

    public enum EnemyCombatState
    {
        Idle = 0,
        Approaching = 1,
        Telegraphing = 2,
        ActiveStrike = 3,
        Recovering = 4,
        Staggered = 5,
        Defeated = 6
    }

    public enum GameEndReason
    {
        None = 0,
        AllThreatsNeutralized = 1,
        KilledCivilian = 2,
        PublicCombatViolation = 3,
        SpyAllowedToPass = 4,
        SuspicionMaxed = 5,
        PlayerDefeated = 6,
        MissionFailed = 7
    }

    public enum StealAttemptOutcome
    {
        Success = 0,
        FailedCaughtLooking = 1,
        LockedNeedTrustOrDistraction = 2,
        AlreadyStolen = 3,
        InvalidState = 4
    }

    public enum AudioCueType
    {
        UiClick = 0,
        ShelfPickup = 1,
        ItemGiveMatch = 2,
        ItemGiveReject = 3,
        StealSuccess = 4,
        StealCaught = 5,
        DoorOpen = 6,
        DoorLock = 7,
        LightSwing = 8,
        HeavySwing = 9,
        HitConfirm = 10,
        EnemyTelegraph = 11,
        ParrySuccess = 12,
        BlockHit = 13,
        Victory = 14,
        Defeat = 15,
        HairPluck = 16,
        PickpocketSuccess = 17,
        DialogueBlip = 18,
        FootstepSoft = 19,
        SuspicionAlert = 20,
        MenuHover = 21,
        MenuConfirm = 22,
        CutsceneBeat = 23,
        NpcStartledTurn = 24,
        ActCasual = 25,
        BluffSuccess = 26,
        FakeIntelSent = 27
    }

    public enum StealthActionType
    {
        None = 0,
        PluckHair = 1,
        Pickpocket = 2
    }

    public enum InteractableKind
    {
        None = 0,
        TownProp = 1,
        NpcTalk = 2,
        NpcBehindStealth = 3,
        AlleyGate = 4,
        FakeIntelDeadDrop = 5
    }

    public enum NpcBehaviorState
    {
        Idle = 0,
        Patrolling = 1,
        Scanning = 2,
        Conversing = 3,
        Distracted = 4,
        Alerted = 5,
        WalkingToAlley = 6,
        InCombat = 7,
        PostPluckScrutiny = 8
    }

    public enum IntelVerdictTag
    {
        Unverified = 0,
        Real = 1,
        Fake = 2
    }
}
