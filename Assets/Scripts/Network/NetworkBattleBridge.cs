using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Message bridge for the online battle, built on NGO custom named messages
/// (no NetworkObject / prefab registration required).
///
/// Both clients run the full battle simulation locally; this bridge carries
/// the player inputs (card selections + choice popups), the initial handshake,
/// and the host-authoritative state sync (HP/MP/GP, hands, turn owner).
/// Randomness is kept in sync via <see cref="BattleRandom"/> seeding.
/// </summary>
public static class NetworkBattleBridge
{
    const string MessageName = "DF_BATTLE";

    enum MsgType : byte
    {
        Hello = 1,        // client -> host : my profile / summon
        MatchConfig = 2,  // host -> client : seed, first turn, host profile / summon
        Attack = 3,       // attacker -> defender : main action card names (0 = pass) + target-self flag
        Defense = 4,      // defender -> attacker : defense card names (0 = allow)
        MagicalSword = 5, // attacker -> defender : optional MP payment choice for Magical Sword
        ResolveState = 6, // host -> client : authoritative HP/MP/GP right after combat resolution
        TurnReady = 7,    // client -> host : finished EndPhase presentation, ready for turn sync
        TurnSync = 8,     // host -> client : authoritative turn-boundary state (status, hands, next turn)
        SummonTurnEndEffects = 9, // host -> client : Garuda/Indra turn-end passive effects (5n)
        TributeBlood = 10, // attacker -> defender : HP paid for Tribute Blood
        DebugInjectCard = 11,        // host -> client : dev-only synchronized hand inject
        DebugInjectCardRequest = 12, // client -> host : dev-only inject request (host applies + forwards)
        Forfeit = 13,                // either peer : voluntary leave (counts as defeat for sender)
        MagicSealerEffect = 14,      // host -> client : Magic Sealer pool destroy presentation
        MagicFountainEffect = 15,    // host -> client : Magic Fountain pool refill presentation
        ArrowOfIndraEffect = 16,     // host -> client : Arrow of Indra hand destroy presentation
        ShiningBarrierApplied = 17,  // either -> peer : incoming attack forced to None element
        HandReload = 18,             // either -> peer : hand reload (selected slot indices)
        ThiefHoodEffect = 19,        // host -> client : Thief's Hood steal payload
        OrbTempestDrawEffect = 20,   // host -> client : Orb of Tempest draw payload
        ShivaIceBarrierDrawEffect = 21, // host -> client : ice barrier draw presentation sync
        HandRoster = 22,             // either -> peer : hand roster after a hand change settles
    }

    public enum RemoteEconomicKind : byte
    {
        None = 0,
        Buy = 1,
        Sell = 2,
        Exchange = 3,
        Prayer = 4,
    }

    /// <summary>Remote peer confirmed a hand reload. Argument is hand indices in draw order.</summary>
    public static event Action<IReadOnlyList<int>> RemoteHandReloadReceived;

    /// <summary>Either peer published the hand roster after a local hand change settled.</summary>
    public static event Action<HandRosterSync> HandRosterReceived;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Development only: both peers apply the same inject (cardName, host-player hand?).</summary>
    public static event Action<string, bool> OnlineDebugInjectReceived;
#endif

    /// <summary>Host -> client: summon turn-end passive effect batch.</summary>
    public struct SummonTurnEndEffectsSync
    {
        public int TurnTag;
        public List<SummonTurnEndEffectEntry> Effects;
    }

    /// <summary>Host -> client: Magic Sealer destroys victim MagicPool entries.</summary>
    public struct MagicSealerEffectSync
    {
        public int TurnTag;
        public bool VictimIsHostPlayer;
        public bool NoTarget;
        public List<string> DestroyedCardNames;
    }

    /// <summary>Host -> client: Magic Fountain refills target MagicPool uses.</summary>
    public struct MagicFountainEffectSync
    {
        public int TurnTag;
        public bool TargetIsHostPlayer;
        public bool NoTarget;
        public List<string> CardNames;
        public List<int> StartUses;
    }

    /// <summary>Host -> client: Arrow of Indra destroys victim hand cards.</summary>
    public struct ArrowOfIndraEffectSync
    {
        public int TurnTag;
        public bool VictimIsHostPlayer;
        public bool NoTarget;
        public List<string> CardNames;
        public List<int> HandIndices;
    }

    /// <summary>Host -> client: Thief's Hood copies incoming attack cards into defender hand.</summary>
    public struct ThiefHoodEffectSync
    {
        public int TurnTag;
        public bool DefenderIsHostPlayer;
        public bool NoEffect;
        public List<string> StolenTemplateNames;
    }

    /// <summary>Host -> client: Orb of Tempest draws one card for the defender.</summary>
    public struct OrbTempestDrawEffectSync
    {
        public int TurnTag;
        public bool DrawerIsHostPlayer;
        public bool Skipped;
        public string DrawnCardName;
    }

    /// <summary>One hand slot: name, face, and whether it was already used this turn.</summary>
    public struct HandRosterSlot
    {
        public string Name;
        public bool FaceUp;
        public bool Used;
    }

    /// <summary>
    /// Hand membership after a change settles.
    /// Own* is the sender's player hand. Mirror* is the sender's copy of the opponent hand.
    /// </summary>
    public struct HandRosterSync
    {
        public bool HasOwn;
        public int OwnRevision;
        /// <summary>Bumps only when card names or order change. Face/used updates do not move this.</summary>
        public int OwnIdentityRevision;
        public List<HandRosterSlot> OwnSlots;
        public bool HasMirror;
        public int MirrorRevision;
        /// <summary>Sender's last applied identity revision of the opponent's own hand.</summary>
        public int ObservedPeerIdentityRevision;
        public List<HandRosterSlot> MirrorSlots;
    }

    /// <summary>Host -> client: Shiva ice barrier transform presentation for one draw.</summary>
    public struct ShivaIceBarrierDrawEffectSync
    {
        public int SequenceId;
        public bool DrawerIsHostPlayer;
        public bool Transformed;
        public string OriginalTemplateAssetName;
        public string FinalTemplateAssetName;
    }

    public struct PeerProfile
    {
        public int SummonIndex;
        public int RankPoints;
        public string PlayerName;
    }

    public struct MatchConfig
    {
        public int Seed;
        public bool HostGoesFirst;
        public PeerProfile HostProfile;
    }

    /// <summary>Attacker's main action: card names plus the self-target toggle state.</summary>
    public struct RemoteAttack
    {
        public List<string> CardNames;
        /// <summary>TOTAL tap toggle: attack aimed at self / recovery aimed at the opponent.</summary>
        public bool TargetSelf;
        public RemoteEconomicKind EconomicKind;
        /// <summary>Buy: card taken from defender hand. Sell: card sold from attacker hand.</summary>
        public string EconomicCardName;
        public int ExchangeBeforeHp;
        public int ExchangeBeforeMp;
        public int ExchangeBeforeGp;
        public int ExchangeAfterHp;
        public int ExchangeAfterMp;
        public int ExchangeAfterGp;
    }

    /// <summary>Magical Sword optional MP payment choice (sent even when declined).</summary>
    public struct MagicalSwordChoice
    {
        public bool Paid;
        public int PowerBonus;
        public int MpCost;
    }

    /// <summary>Tribute Blood HP payment (sent even when 0).</summary>
    public struct TributeBloodChoice
    {
        public int HpPaid;
    }

    /// <summary>Host-authoritative status snapshot (host side / client side, network perspective).</summary>
    public struct SideStatus
    {
        public int Hp;
        public int Mp;
        public int Gp;
    }

    /// <summary>Host -> client: authoritative HP/MP/GP right after combat resolution.</summary>
    public struct ResolveStateSync
    {
        public int TurnTag;
        public SideStatus Host;
        public SideStatus Client;
        /// <summary>Host-side player consumed near-death card name (empty if none).</summary>
        public string HostNearDeathCardName;
        /// <summary>Client-side player consumed near-death card name (empty if none).</summary>
        public string ClientNearDeathCardName;
    }

    /// <summary>Host -> client: authoritative turn-boundary state.</summary>
    public struct TurnBoundarySync
    {
        public int TurnTag;
        /// <summary>True when the HOST owns the next turn.</summary>
        public bool HostOwnsNextTurn;
        public SideStatus Host;
        public SideStatus Client;
        public int HostSummonIndex;
        public int ClientSummonIndex;
        public int HostOwnTurnsEnded;
        public int ClientOwnTurnsEnded;
        public List<string> HostHand;
        public List<string> ClientHand;
        public ArchMagicSideSync HostArchMagic;
        public ArchMagicSideSync ClientArchMagic;
    }

    /// <summary>大魔法詠唱状態（ターン境界同期）。RemainingTurns が 0 以下なら非詠唱。</summary>
    public struct ArchMagicSideSync
    {
        public int RemainingTurns;
        public int BarrierRemaining;
        public string CardName;
        /// <summary>効果対象が詠唱者本人か。</summary>
        public bool TargetSelf;
    }

    static bool _registered;
    static ulong _remoteClientId;

    static readonly Queue<RemoteAttack> _attackQueue = new();
    static readonly Queue<List<string>> _defenseQueue = new();
    static readonly Queue<MagicalSwordChoice> _magicalSwordQueue = new();
    static readonly Queue<TributeBloodChoice> _tributeBloodQueue = new();
    static readonly Queue<ResolveStateSync> _resolveStateQueue = new();
    static readonly Queue<int> _turnReadyQueue = new();
    static readonly Queue<TurnBoundarySync> _turnSyncQueue = new();
    static readonly Queue<SummonTurnEndEffectsSync> _summonTurnEndEffectsQueue = new();
    static readonly Queue<MagicSealerEffectSync> _magicSealerEffectQueue = new();
    static readonly Queue<MagicFountainEffectSync> _magicFountainEffectQueue = new();
    static readonly Queue<ArrowOfIndraEffectSync> _arrowOfIndraEffectQueue = new();
    static readonly Queue<ThiefHoodEffectSync> _thiefHoodEffectQueue = new();
    static readonly Queue<OrbTempestDrawEffectSync> _orbTempestDrawEffectQueue = new();
    static readonly Queue<ShivaIceBarrierDrawEffectSync> _shivaIceBarrierDrawEffectQueue = new();

    static TaskCompletionSource<RemoteAttack> _attackWaiter;
    static TaskCompletionSource<List<string>> _defenseWaiter;
    static TaskCompletionSource<MagicalSwordChoice> _magicalSwordWaiter;
    static TaskCompletionSource<TributeBloodChoice> _tributeBloodWaiter;
    static TaskCompletionSource<ResolveStateSync> _resolveStateWaiter;
    static TaskCompletionSource<int> _turnReadyWaiter;
    static TaskCompletionSource<TurnBoundarySync> _turnSyncWaiter;
    static TaskCompletionSource<SummonTurnEndEffectsSync> _summonTurnEndEffectsWaiter;
    static TaskCompletionSource<MagicSealerEffectSync> _magicSealerEffectWaiter;
    static TaskCompletionSource<MagicFountainEffectSync> _magicFountainEffectWaiter;
    static TaskCompletionSource<ArrowOfIndraEffectSync> _arrowOfIndraEffectWaiter;
    static TaskCompletionSource<ThiefHoodEffectSync> _thiefHoodEffectWaiter;
    static TaskCompletionSource<OrbTempestDrawEffectSync> _orbTempestDrawEffectWaiter;
    static TaskCompletionSource<ShivaIceBarrierDrawEffectSync> _shivaIceBarrierDrawEffectWaiter;
    static TaskCompletionSource<PeerProfile> _helloWaiter;
    static TaskCompletionSource<MatchConfig> _configWaiter;

    /// <summary>Raised when the remote peer disconnects mid-session.</summary>
    public static event Action RemoteDisconnected;

    /// <summary>Raised when the remote peer sends an explicit forfeit before disconnect.</summary>
    public static event Action RemoteForfeitReceived;

    public static bool IsInitialized => _registered;

    public static void Initialize()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            Debug.LogError("[NetworkBattleBridge] NetworkManager missing");
            return;
        }

        if (_registered) return;
        _registered = true;

        nm.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, OnMessageReceived);
        nm.OnClientDisconnectCallback += OnClientDisconnected;
        _remoteClientId = NetworkManager.ServerClientId; // valid for the client role
        Debug.Log("[NetworkBattleBridge] Initialized");
    }

    /// <summary>Host only: remember the connected client as the message target.</summary>
    public static void SetRemoteClientId(ulong clientId) => _remoteClientId = clientId;

    public static void Reset()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null && _registered)
        {
            nm.CustomMessagingManager?.UnregisterNamedMessageHandler(MessageName);
            nm.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        _registered = false;
        CancelPendingWaits();
    }

    /// <summary>
    /// Cancel in-flight WaitFor* tasks without tearing down the message handler (mid-battle opponent leave).
    /// </summary>
    public static void CancelPendingWaits()
    {
        _attackQueue.Clear();
        _defenseQueue.Clear();
        _magicalSwordQueue.Clear();
        _tributeBloodQueue.Clear();
        _resolveStateQueue.Clear();
        _turnReadyQueue.Clear();
        _turnSyncQueue.Clear();
        _summonTurnEndEffectsQueue.Clear();
        _magicSealerEffectQueue.Clear();
        _magicFountainEffectQueue.Clear();
        _arrowOfIndraEffectQueue.Clear();
        _thiefHoodEffectQueue.Clear();
        _orbTempestDrawEffectQueue.Clear();
        _shivaIceBarrierDrawEffectQueue.Clear();
        _attackWaiter?.TrySetCanceled();
        _defenseWaiter?.TrySetCanceled();
        _magicalSwordWaiter?.TrySetCanceled();
        _tributeBloodWaiter?.TrySetCanceled();
        _resolveStateWaiter?.TrySetCanceled();
        _turnReadyWaiter?.TrySetCanceled();
        _turnSyncWaiter?.TrySetCanceled();
        _summonTurnEndEffectsWaiter?.TrySetCanceled();
        _magicSealerEffectWaiter?.TrySetCanceled();
        _magicFountainEffectWaiter?.TrySetCanceled();
        _arrowOfIndraEffectWaiter?.TrySetCanceled();
        _thiefHoodEffectWaiter?.TrySetCanceled();
        _orbTempestDrawEffectWaiter?.TrySetCanceled();
        _shivaIceBarrierDrawEffectWaiter?.TrySetCanceled();
        _helloWaiter?.TrySetCanceled();
        _configWaiter?.TrySetCanceled();
        _attackWaiter = null;
        _defenseWaiter = null;
        _magicalSwordWaiter = null;
        _tributeBloodWaiter = null;
        _resolveStateWaiter = null;
        _turnReadyWaiter = null;
        _turnSyncWaiter = null;
        _summonTurnEndEffectsWaiter = null;
        _magicSealerEffectWaiter = null;
        _magicFountainEffectWaiter = null;
        _arrowOfIndraEffectWaiter = null;
        _thiefHoodEffectWaiter = null;
        _orbTempestDrawEffectWaiter = null;
        _shivaIceBarrierDrawEffectWaiter = null;
        _helloWaiter = null;
        _configWaiter = null;
    }

    static void OnClientDisconnected(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        // On the client role any disconnect means the session ended.
        // On the host role only the remote client matters.
        if (nm != null && nm.IsHost && clientId == nm.LocalClientId) return;
        Debug.LogWarning($"[NetworkBattleBridge] Remote disconnected (clientId={clientId})");
        RemoteDisconnected?.Invoke();
    }

    // ==================== Handshake ====================

    public static void SendHello(PeerProfile profile)
    {
        using var writer = new FastBufferWriter(512, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.Hello);
        writer.WriteValueSafe(profile.SummonIndex);
        writer.WriteValueSafe(profile.RankPoints);
        writer.WriteValueSafe(profile.PlayerName ?? "");
        Send(writer);
    }

    public static void SendMatchConfig(MatchConfig config)
    {
        using var writer = new FastBufferWriter(512, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.MatchConfig);
        writer.WriteValueSafe(config.Seed);
        writer.WriteValueSafe(config.HostGoesFirst);
        writer.WriteValueSafe(config.HostProfile.SummonIndex);
        writer.WriteValueSafe(config.HostProfile.RankPoints);
        writer.WriteValueSafe(config.HostProfile.PlayerName ?? "");
        Send(writer);
    }

    public static Task<PeerProfile> WaitForHelloAsync(CancellationToken ct)
    {
        _helloWaiter = new TaskCompletionSource<PeerProfile>(TaskCreationOptions.RunContinuationsAsynchronously);
        ct.Register(() => _helloWaiter?.TrySetCanceled());
        return _helloWaiter.Task;
    }

    public static Task<MatchConfig> WaitForMatchConfigAsync(CancellationToken ct)
    {
        _configWaiter = new TaskCompletionSource<MatchConfig>(TaskCreationOptions.RunContinuationsAsynchronously);
        ct.Register(() => _configWaiter?.TrySetCanceled());
        return _configWaiter.Task;
    }

    // ==================== Battle inputs ====================

    public static void SendAttackSelection(IReadOnlyList<CardData> cards, bool targetSelf = false)
    {
        using var writer = new FastBufferWriter(2048, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.Attack);
        WriteCardNames(writer, cards, out int count);
        writer.WriteValueSafe(targetSelf);
        WriteEconomicPayload(writer, RemoteEconomicKind.None, "", 0, 0, 0, 0, 0, 0);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent Attack ({count} cards, targetSelf={targetSelf})");
    }

    public static void SendEconomicBuy(string targetCardName)
    {
        using var writer = new FastBufferWriter(256, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.Attack);
        writer.WriteValueSafe(1);
        writer.WriteValueSafe(EconomicActionNames.Buy);
        writer.WriteValueSafe(false);
        WriteEconomicPayload(writer, RemoteEconomicKind.Buy, targetCardName, 0, 0, 0, 0, 0, 0);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent Economic Buy (target={targetCardName})");
    }

    public static void SendEconomicSell(string soldCardName)
    {
        using var writer = new FastBufferWriter(256, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.Attack);
        writer.WriteValueSafe(1);
        writer.WriteValueSafe(EconomicActionNames.Sell);
        writer.WriteValueSafe(false);
        WriteEconomicPayload(writer, RemoteEconomicKind.Sell, soldCardName, 0, 0, 0, 0, 0, 0);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent Economic Sell (card={soldCardName})");
    }

    public static void SendEconomicExchange(
        int beforeHp, int beforeMp, int beforeGp,
        int afterHp, int afterMp, int afterGp)
    {
        using var writer = new FastBufferWriter(128, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.Attack);
        writer.WriteValueSafe(0);
        writer.WriteValueSafe(false);
        WriteEconomicPayload(writer, RemoteEconomicKind.Exchange, "", beforeHp, beforeMp, beforeGp, afterHp, afterMp, afterGp);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent Economic Exchange (before HP/MP/GP={beforeHp}/{beforeMp}/{beforeGp} -> after={afterHp}/{afterMp}/{afterGp})");
    }

    public static void SendPrayer()
    {
        using var writer = new FastBufferWriter(128, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.Attack);
        writer.WriteValueSafe(0);
        writer.WriteValueSafe(false);
        WriteEconomicPayload(writer, RemoteEconomicKind.Prayer, "", 0, 0, 0, 0, 0, 0);
        Send(writer);
        Debug.Log("[NetworkBattleBridge] Sent Prayer");
    }

    static void WriteEconomicPayload(
        FastBufferWriter writer,
        RemoteEconomicKind kind,
        string cardName,
        int beforeHp,
        int beforeMp,
        int beforeGp,
        int afterHp,
        int afterMp,
        int afterGp)
    {
        writer.WriteValueSafe((byte)kind);
        writer.WriteValueSafe(cardName ?? "");
        writer.WriteValueSafe(beforeHp);
        writer.WriteValueSafe(beforeMp);
        writer.WriteValueSafe(beforeGp);
        writer.WriteValueSafe(afterHp);
        writer.WriteValueSafe(afterMp);
        writer.WriteValueSafe(afterGp);
    }

    static void ReadEconomicPayload(FastBufferReader reader, ref RemoteAttack attack)
    {
        reader.ReadValueSafe(out byte kindRaw);
        attack.EconomicKind = (RemoteEconomicKind)kindRaw;
        reader.ReadValueSafe(out attack.EconomicCardName);
        reader.ReadValueSafe(out attack.ExchangeBeforeHp);
        reader.ReadValueSafe(out attack.ExchangeBeforeMp);
        reader.ReadValueSafe(out attack.ExchangeBeforeGp);
        reader.ReadValueSafe(out attack.ExchangeAfterHp);
        reader.ReadValueSafe(out attack.ExchangeAfterMp);
        reader.ReadValueSafe(out attack.ExchangeAfterGp);
    }

    public static void SendDefenseSelection(IReadOnlyList<CardData> cards)
    {
        using var writer = new FastBufferWriter(2048, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.Defense);
        WriteCardNames(writer, cards, out int count);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent Defense ({count} cards)");
    }

    /// <summary>Notify peer of a confirmed hand reload. Indices are in draw order.</summary>
    public static void SendHandReload(IReadOnlyList<int> handIndices)
    {
        using var writer = new FastBufferWriter(256, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.HandReload);
        int count = handIndices != null ? handIndices.Count : 0;
        writer.WriteValueSafe(count);
        for (int i = 0; i < count; i++)
            writer.WriteValueSafe(handIndices[i]);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent HandReload ({count} slots)");
    }

    /// <summary>Publish hand rosters that changed since the previous send. Parts that did not change are omitted.</summary>
    public static void SendHandRoster(HandRosterSync sync)
    {
        using var writer = new FastBufferWriter(1024, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.HandRoster);
        writer.WriteValueSafe(sync.HasOwn);
        if (sync.HasOwn)
        {
            writer.WriteValueSafe(sync.OwnRevision);
            writer.WriteValueSafe(sync.OwnIdentityRevision);
            WriteHandRosterSlots(writer, sync.OwnSlots);
        }

        writer.WriteValueSafe(sync.HasMirror);
        if (sync.HasMirror)
        {
            writer.WriteValueSafe(sync.MirrorRevision);
            writer.WriteValueSafe(sync.ObservedPeerIdentityRevision);
            WriteHandRosterSlots(writer, sync.MirrorSlots);
        }

        Send(writer);
    }

    /// <summary>Notify opponent that the local player forfeits (leaves battle).</summary>
    public static void SendForfeit()
    {
        using var writer = new FastBufferWriter(16, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.Forfeit);
        Send(writer);
        Debug.Log("[NetworkBattleBridge] Sent Forfeit");
    }

    public static void SendMagicalSwordChoice(bool paid, int powerBonus, int mpCost)
    {
        using var writer = new FastBufferWriter(64, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.MagicalSword);
        writer.WriteValueSafe(paid);
        writer.WriteValueSafe(powerBonus);
        writer.WriteValueSafe(mpCost);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent MagicalSword choice (paid={paid}, bonus={powerBonus})");
    }

    public static void SendTributeBloodChoice(int hpPaid)
    {
        using var writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.TributeBlood);
        writer.WriteValueSafe(hpPaid);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent TributeBlood choice (hpPaid={hpPaid})");
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Host only: notify client to apply the same debug hand inject.</summary>
    public static void SendDebugInjectCard(string cardName, bool targetIsHostPlayer)
    {
        using var writer = new FastBufferWriter(256, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.DebugInjectCard);
        writer.WriteValueSafe(cardName ?? "");
        writer.WriteValueSafe(targetIsHostPlayer);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent DebugInjectCard ({cardName}, hostPlayer={targetIsHostPlayer})");
    }

    /// <summary>Client -> host: ask host to inject symmetrically and forward to client.</summary>
    public static void SendDebugInjectCardRequest(string cardName, bool targetIsHostPlayer)
    {
        using var writer = new FastBufferWriter(256, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.DebugInjectCardRequest);
        writer.WriteValueSafe(cardName ?? "");
        writer.WriteValueSafe(targetIsHostPlayer);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent DebugInjectCardRequest ({cardName}, hostPlayer={targetIsHostPlayer})");
    }
#endif

    /// <summary>True while blocked waiting for remote attack or defense selection.</summary>
    public static bool IsWaitingForRemoteSelection()
        => _attackWaiter != null || _defenseWaiter != null;

    /// <summary>Wait for the opponent's main action (empty list = pass).</summary>
    public static Task<RemoteAttack> WaitForRemoteAttackAsync(CancellationToken ct)
        => WaitFromQueue(_attackQueue, ref _attackWaiter, ct);

    /// <summary>Wait for the opponent's defense pick (empty list = allow).</summary>
    public static Task<List<string>> WaitForRemoteDefenseAsync(CancellationToken ct)
        => WaitFromQueue(_defenseQueue, ref _defenseWaiter, ct);

    /// <summary>Wait for the attacker's Magical Sword MP payment choice.</summary>
    public static Task<MagicalSwordChoice> WaitForMagicalSwordChoiceAsync(CancellationToken ct)
        => WaitFromQueue(_magicalSwordQueue, ref _magicalSwordWaiter, ct);

    /// <summary>Wait for the attacker's Tribute Blood HP payment choice.</summary>
    public static Task<TributeBloodChoice> WaitForTributeBloodChoiceAsync(CancellationToken ct)
        => WaitFromQueue(_tributeBloodQueue, ref _tributeBloodWaiter, ct);

    // ==================== Host-authoritative state sync ====================

    public static void SendResolveState(ResolveStateSync sync)
    {
        using var writer = new FastBufferWriter(256, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.ResolveState);
        writer.WriteValueSafe(sync.TurnTag);
        WriteSideStatus(writer, sync.Host);
        WriteSideStatus(writer, sync.Client);
        writer.WriteValueSafe(sync.HostNearDeathCardName ?? "");
        writer.WriteValueSafe(sync.ClientNearDeathCardName ?? "");
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent ResolveState (tag={sync.TurnTag})");
    }

    public static void SendTurnReady(int turnTag)
    {
        using var writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe((byte)MsgType.TurnReady);
        writer.WriteValueSafe(turnTag);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent TurnReady (tag={turnTag})");
    }

    public static void SendTurnSync(TurnBoundarySync sync)
    {
        using var writer = new FastBufferWriter(4096, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.TurnSync);
        writer.WriteValueSafe(sync.TurnTag);
        writer.WriteValueSafe(sync.HostOwnsNextTurn);
        WriteSideStatus(writer, sync.Host);
        WriteSideStatus(writer, sync.Client);
        writer.WriteValueSafe(sync.HostSummonIndex);
        writer.WriteValueSafe(sync.ClientSummonIndex);
        writer.WriteValueSafe(sync.HostOwnTurnsEnded);
        writer.WriteValueSafe(sync.ClientOwnTurnsEnded);
        WriteStringList(writer, sync.HostHand);
        WriteStringList(writer, sync.ClientHand);
        WriteArchMagicSideSync(writer, sync.HostArchMagic);
        WriteArchMagicSideSync(writer, sync.ClientArchMagic);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent TurnSync (tag={sync.TurnTag}, hostNext={sync.HostOwnsNextTurn})");
    }

    /// <summary>Host only: send Garuda/Indra turn-end passive effects for the current 5n milestone.</summary>
    public static void SendSummonTurnEndEffects(int turnTag, List<SummonTurnEndEffectEntry> effects)
    {
        using var writer = new FastBufferWriter(1024, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.SummonTurnEndEffects);
        writer.WriteValueSafe(turnTag);
        WriteSummonTurnEndEffects(writer, effects);
        Send(writer);
        int count = effects != null ? effects.Count : 0;
        Debug.Log($"[NetworkBattleBridge] Sent SummonTurnEndEffects (tag={turnTag}, count={count})");
    }

    /// <summary>Host only: Magic Sealer pool destroy presentation payload.</summary>
    public static void SendMagicSealerEffect(int turnTag, MagicSealerEffectSync sync)
    {
        using var writer = new FastBufferWriter(512, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.MagicSealerEffect);
        WriteMagicSealerEffectSync(writer, turnTag, sync);
        Send(writer);
        int count = sync.DestroyedCardNames != null ? sync.DestroyedCardNames.Count : 0;
        Debug.Log($"[NetworkBattleBridge] Sent MagicSealerEffect (tag={turnTag}, count={count}, noTarget={sync.NoTarget})");
    }

    /// <summary>Client only: wait for host-authoritative Magic Sealer effect.</summary>
    public static async Task<MagicSealerEffectSync> WaitForMagicSealerEffectAsync(
        int turnTag,
        CancellationToken ct,
        int timeoutMs = 20000)
    {
        for (int attempt = 0; ; attempt++)
        {
            MagicSealerEffectSync sync;
            if (_magicSealerEffectQueue.Count > 0)
            {
                sync = _magicSealerEffectQueue.Dequeue();
            }
            else
            {
                var tcs = new TaskCompletionSource<MagicSealerEffectSync>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _magicSealerEffectWaiter = tcs;
                ct.Register(() => tcs.TrySetCanceled());

                var waitTask = tcs.Task;
                var finished = await Task.WhenAny(waitTask, Task.Delay(timeoutMs, ct));
                if (finished != waitTask || ct.IsCancellationRequested)
                {
                    Debug.LogWarning("[NetworkBattleBridge] MagicSealerEffect wait timed out");
                    return new MagicSealerEffectSync { NoTarget = true, DestroyedCardNames = new List<string>() };
                }

                sync = await waitTask;
            }

            if (sync.TurnTag >= turnTag || attempt >= 3)
                return sync;

            Debug.Log($"[NetworkBattleBridge] Discarding stale MagicSealerEffect (tag={sync.TurnTag})");
        }
    }

    /// <summary>Host only: Magic Fountain pool refill presentation payload.</summary>
    public static void SendMagicFountainEffect(int turnTag, MagicFountainEffectSync sync)
    {
        using var writer = new FastBufferWriter(512, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.MagicFountainEffect);
        WriteMagicFountainEffectSync(writer, turnTag, sync);
        Send(writer);
        int count = sync.CardNames != null ? sync.CardNames.Count : 0;
        Debug.Log($"[NetworkBattleBridge] Sent MagicFountainEffect (tag={turnTag}, count={count}, noTarget={sync.NoTarget})");
    }

    /// <summary>Client only: wait for host-authoritative Magic Fountain effect.</summary>
    public static async Task<MagicFountainEffectSync> WaitForMagicFountainEffectAsync(
        int turnTag,
        CancellationToken ct,
        int timeoutMs = 20000)
    {
        for (int attempt = 0; ; attempt++)
        {
            MagicFountainEffectSync sync;
            if (_magicFountainEffectQueue.Count > 0)
            {
                sync = _magicFountainEffectQueue.Dequeue();
            }
            else
            {
                var tcs = new TaskCompletionSource<MagicFountainEffectSync>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _magicFountainEffectWaiter = tcs;
                ct.Register(() => tcs.TrySetCanceled());

                var waitTask = tcs.Task;
                var finished = await Task.WhenAny(waitTask, Task.Delay(timeoutMs, ct));
                if (finished != waitTask || ct.IsCancellationRequested)
                {
                    Debug.LogWarning("[NetworkBattleBridge] MagicFountainEffect wait timed out");
                    return new MagicFountainEffectSync
                    {
                        NoTarget = true,
                        CardNames = new List<string>(),
                        StartUses = new List<int>(),
                    };
                }

                sync = await waitTask;
            }

            if (sync.TurnTag >= turnTag || attempt >= 3)
                return sync;

            Debug.Log($"[NetworkBattleBridge] Discarding stale MagicFountainEffect (tag={sync.TurnTag})");
        }
    }

    /// <summary>Host only: Arrow of Indra hand destroy presentation payload.</summary>
    public static void SendArrowOfIndraEffect(int turnTag, ArrowOfIndraEffectSync sync)
    {
        using var writer = new FastBufferWriter(512, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.ArrowOfIndraEffect);
        WriteArrowOfIndraEffectSync(writer, turnTag, sync);
        Send(writer);
        int count = sync.CardNames != null ? sync.CardNames.Count : 0;
        Debug.Log($"[NetworkBattleBridge] Sent ArrowOfIndraEffect (tag={turnTag}, count={count}, noTarget={sync.NoTarget})");
    }

    /// <summary>Client only: wait for host-authoritative Arrow of Indra effect.</summary>
    public static async Task<ArrowOfIndraEffectSync> WaitForArrowOfIndraEffectAsync(
        int turnTag,
        CancellationToken ct,
        int timeoutMs = 20000)
    {
        for (int attempt = 0; ; attempt++)
        {
            ArrowOfIndraEffectSync sync;
            if (_arrowOfIndraEffectQueue.Count > 0)
            {
                sync = _arrowOfIndraEffectQueue.Dequeue();
            }
            else
            {
                var tcs = new TaskCompletionSource<ArrowOfIndraEffectSync>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _arrowOfIndraEffectWaiter = tcs;
                ct.Register(() => tcs.TrySetCanceled());

                var waitTask = tcs.Task;
                var finished = await Task.WhenAny(waitTask, Task.Delay(timeoutMs, ct));
                if (finished != waitTask || ct.IsCancellationRequested)
                {
                    Debug.LogWarning("[NetworkBattleBridge] ArrowOfIndraEffect wait timed out");
                    return new ArrowOfIndraEffectSync
                    {
                        NoTarget = true,
                        CardNames = new List<string>(),
                        HandIndices = new List<int>(),
                    };
                }

                sync = await waitTask;
            }

            if (sync.TurnTag >= turnTag || attempt >= 3)
                return sync;

            Debug.Log($"[NetworkBattleBridge] Discarding stale ArrowOfIndraEffect (tag={sync.TurnTag})");
        }
    }

    /// <summary>Host only: Orb of Tempest draw payload.</summary>
    public static void SendOrbTempestDrawEffect(int turnTag, OrbTempestDrawEffectSync sync)
    {
        using var writer = new FastBufferWriter(256, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.OrbTempestDrawEffect);
        WriteOrbTempestDrawEffectSync(writer, turnTag, sync);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent OrbTempestDrawEffect (tag={turnTag}, skipped={sync.Skipped}, card={sync.DrawnCardName})");
    }

    /// <summary>Client only: wait for host-authoritative Orb of Tempest draw.</summary>
    public static async Task<OrbTempestDrawEffectSync> WaitForOrbTempestDrawEffectAsync(
        int turnTag,
        CancellationToken ct,
        int timeoutMs = 20000)
    {
        for (int attempt = 0; ; attempt++)
        {
            OrbTempestDrawEffectSync sync;
            if (_orbTempestDrawEffectQueue.Count > 0)
            {
                sync = _orbTempestDrawEffectQueue.Dequeue();
            }
            else
            {
                var tcs = new TaskCompletionSource<OrbTempestDrawEffectSync>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _orbTempestDrawEffectWaiter = tcs;
                ct.Register(() => tcs.TrySetCanceled());

                var waitTask = tcs.Task;
                var finished = await Task.WhenAny(waitTask, Task.Delay(timeoutMs, ct));
                if (finished != waitTask || ct.IsCancellationRequested)
                {
                    Debug.LogWarning("[NetworkBattleBridge] OrbTempestDrawEffect wait timed out");
                    return new OrbTempestDrawEffectSync { Skipped = true };
                }

                sync = await waitTask;
            }

            if (sync.TurnTag >= turnTag || attempt >= 3)
                return sync;

            Debug.Log($"[NetworkBattleBridge] Discarding stale OrbTempestDrawEffect (tag={sync.TurnTag})");
        }
    }

    /// <summary>Host only: Shiva ice barrier draw presentation sync.</summary>
    public static void SendShivaIceBarrierDrawEffect(ShivaIceBarrierDrawEffectSync sync)
    {
        using var writer = new FastBufferWriter(256, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.ShivaIceBarrierDrawEffect);
        WriteShivaIceBarrierDrawEffectSync(writer, sync);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent ShivaIceBarrierDrawEffect (seq={sync.SequenceId}, transformed={sync.Transformed})");
    }

    /// <summary>Client only: wait for host ice barrier draw presentation sync.</summary>
    public static async Task<ShivaIceBarrierDrawEffectSync> WaitForShivaIceBarrierDrawEffectAsync(
        int sequenceId,
        CancellationToken ct,
        int timeoutMs = 20000)
    {
        for (int attempt = 0; ; attempt++)
        {
            ShivaIceBarrierDrawEffectSync sync;
            if (_shivaIceBarrierDrawEffectQueue.Count > 0)
            {
                sync = _shivaIceBarrierDrawEffectQueue.Dequeue();
            }
            else
            {
                var tcs = new TaskCompletionSource<ShivaIceBarrierDrawEffectSync>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _shivaIceBarrierDrawEffectWaiter = tcs;
                ct.Register(() => tcs.TrySetCanceled());

                var waitTask = tcs.Task;
                var finished = await Task.WhenAny(waitTask, Task.Delay(timeoutMs, ct));
                if (finished != waitTask || ct.IsCancellationRequested)
                {
                    Debug.LogWarning("[NetworkBattleBridge] ShivaIceBarrierDrawEffect wait timed out");
                    return new ShivaIceBarrierDrawEffectSync { SequenceId = sequenceId };
                }

                sync = await waitTask;
            }

            if (sync.SequenceId >= sequenceId || attempt >= 3)
                return sync;

            Debug.Log($"[NetworkBattleBridge] Discarding stale ShivaIceBarrierDrawEffect (seq={sync.SequenceId})");
        }
    }

    /// <summary>Notify peer that Shining Barrier stripped incoming attack element.</summary>
    public static void SendShiningBarrierApplied(int turnTag)
    {
        using var writer = new FastBufferWriter(16, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.ShiningBarrierApplied);
        writer.WriteValueSafe(turnTag);
        Send(writer);
        Debug.Log($"[NetworkBattleBridge] Sent ShiningBarrierApplied (tag={turnTag})");
    }

    /// <summary>Host only: Thief's Hood steal presentation payload.</summary>
    public static void SendThiefHoodEffect(int turnTag, ThiefHoodEffectSync sync)
    {
        using var writer = new FastBufferWriter(512, Allocator.Temp, 65536);
        writer.WriteValueSafe((byte)MsgType.ThiefHoodEffect);
        WriteThiefHoodEffectSync(writer, turnTag, sync);
        Send(writer);
        int count = sync.StolenTemplateNames != null ? sync.StolenTemplateNames.Count : 0;
        Debug.Log($"[NetworkBattleBridge] Sent ThiefHoodEffect (tag={turnTag}, count={count}, noEffect={sync.NoEffect})");
    }

    /// <summary>Client only: wait for host-authoritative Thief's Hood effect.</summary>
    public static async Task<ThiefHoodEffectSync> WaitForThiefHoodEffectAsync(
        int turnTag,
        CancellationToken ct,
        int timeoutMs = 20000)
    {
        for (int attempt = 0; ; attempt++)
        {
            ThiefHoodEffectSync sync;
            if (_thiefHoodEffectQueue.Count > 0)
            {
                sync = _thiefHoodEffectQueue.Dequeue();
            }
            else
            {
                var tcs = new TaskCompletionSource<ThiefHoodEffectSync>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _thiefHoodEffectWaiter = tcs;
                ct.Register(() => tcs.TrySetCanceled());

                var waitTask = tcs.Task;
                var finished = await Task.WhenAny(waitTask, Task.Delay(timeoutMs, ct));
                if (finished != waitTask || ct.IsCancellationRequested)
                {
                    Debug.LogWarning("[NetworkBattleBridge] ThiefHoodEffect wait timed out");
                    return new ThiefHoodEffectSync
                    {
                        NoEffect = true,
                        StolenTemplateNames = new List<string>(),
                    };
                }

                sync = await waitTask;
            }

            if (sync.TurnTag >= turnTag || attempt >= 3)
                return sync;

            Debug.Log($"[NetworkBattleBridge] Discarding stale ThiefHoodEffect (tag={sync.TurnTag})");
        }
    }

    /// <summary>Client only: wait for host-authoritative summon turn-end effects.</summary>
    public static async Task<List<SummonTurnEndEffectEntry>> WaitForSummonTurnEndEffectsAsync(
        int turnTag,
        CancellationToken ct,
        int timeoutMs = 20000)
    {
        for (int attempt = 0; ; attempt++)
        {
            SummonTurnEndEffectsSync sync;
            if (_summonTurnEndEffectsQueue.Count > 0)
            {
                sync = _summonTurnEndEffectsQueue.Dequeue();
            }
            else
            {
                var tcs = new TaskCompletionSource<SummonTurnEndEffectsSync>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _summonTurnEndEffectsWaiter = tcs;
                ct.Register(() => tcs.TrySetCanceled());

                var waitTask = tcs.Task;
                var finished = await Task.WhenAny(waitTask, Task.Delay(timeoutMs, ct));
                if (finished != waitTask || ct.IsCancellationRequested)
                {
                    Debug.LogWarning("[NetworkBattleBridge] SummonTurnEndEffects wait timed out");
                    return new List<SummonTurnEndEffectEntry>();
                }

                sync = await waitTask;
            }

            if (sync.TurnTag >= turnTag || attempt >= 3)
                return sync.Effects ?? new List<SummonTurnEndEffectEntry>();

            Debug.Log($"[NetworkBattleBridge] Discarding stale SummonTurnEndEffects (tag={sync.TurnTag})");
        }
    }

    /// <summary>Client only: wait for the host's post-combat authoritative status.</summary>
    public static Task<ResolveStateSync> WaitForResolveStateAsync(CancellationToken ct)
        => WaitFromQueue(_resolveStateQueue, ref _resolveStateWaiter, ct);

    /// <summary>Host only: wait for the client's end-of-turn ready signal.</summary>
    public static Task<int> WaitForTurnReadyAsync(CancellationToken ct)
        => WaitFromQueue(_turnReadyQueue, ref _turnReadyWaiter, ct);

    /// <summary>Client only: wait for the host's turn-boundary state sync.</summary>
    public static Task<TurnBoundarySync> WaitForTurnSyncAsync(CancellationToken ct)
        => WaitFromQueue(_turnSyncQueue, ref _turnSyncWaiter, ct);

    // ==================== Internals ====================

    static Task<T> WaitFromQueue<T>(
        Queue<T> queue,
        ref TaskCompletionSource<T> waiter,
        CancellationToken ct)
    {
        if (queue.Count > 0)
            return Task.FromResult(queue.Dequeue());

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        waiter = tcs;
        ct.Register(() => tcs.TrySetCanceled());
        return tcs.Task;
    }

    static void Dispatch<T>(Queue<T> queue, ref TaskCompletionSource<T> waiter, T value)
    {
        var tcs = waiter;
        waiter = null;
        if (tcs != null && tcs.TrySetResult(value))
            return;
        queue.Enqueue(value);
    }

    static void WriteCardNames(FastBufferWriter writer, IReadOnlyList<CardData> cards, out int count)
    {
        count = 0;
        if (cards != null)
        {
            for (int i = 0; i < cards.Count; i++)
                if (cards[i] != null) count++;
        }

        writer.WriteValueSafe(count);
        if (cards != null)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] == null) continue;
                writer.WriteValueSafe(cards[i].cardName ?? "");
            }
        }
    }

    static void WriteHandRosterSlots(FastBufferWriter writer, List<HandRosterSlot> slots)
    {
        int count = slots != null ? slots.Count : 0;
        if (count > 18) count = 18;
        writer.WriteValueSafe(count);
        for (int i = 0; i < count; i++)
        {
            var slot = slots[i];
            writer.WriteValueSafe(slot.Name ?? "");
            byte flags = 0;
            if (slot.FaceUp) flags |= 1;
            if (slot.Used) flags |= 2;
            writer.WriteValueSafe(flags);
        }
    }

    static List<HandRosterSlot> ReadHandRosterSlots(FastBufferReader reader)
    {
        reader.ReadValueSafe(out int count);
        if (count < 0) count = 0;
        if (count > 18) count = 18;
        var list = new List<HandRosterSlot>(count);
        for (int i = 0; i < count; i++)
        {
            reader.ReadValueSafe(out string name);
            reader.ReadValueSafe(out byte flags);
            list.Add(new HandRosterSlot
            {
                Name = name ?? "",
                FaceUp = (flags & 1) != 0,
                Used = (flags & 2) != 0,
            });
        }

        return list;
    }

    static void WriteStringList(FastBufferWriter writer, List<string> list)
    {
        int count = list != null ? list.Count : 0;
        writer.WriteValueSafe(count);
        for (int i = 0; i < count; i++)
            writer.WriteValueSafe(list[i] ?? "");
    }

    static List<string> ReadStringList(FastBufferReader reader)
    {
        reader.ReadValueSafe(out int count);
        var list = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            reader.ReadValueSafe(out string s);
            list.Add(s);
        }
        return list;
    }

    static void WriteIntList(FastBufferWriter writer, List<int> list)
    {
        int count = list != null ? list.Count : 0;
        writer.WriteValueSafe(count);
        for (int i = 0; i < count; i++)
            writer.WriteValueSafe(list[i]);
    }

    static List<int> ReadIntList(FastBufferReader reader)
    {
        reader.ReadValueSafe(out int count);
        var list = new List<int>(count);
        for (int i = 0; i < count; i++)
        {
            reader.ReadValueSafe(out int value);
            list.Add(value);
        }
        return list;
    }

    static void WriteArchMagicSideSync(FastBufferWriter writer, ArchMagicSideSync sync)
    {
        writer.WriteValueSafe(sync.RemainingTurns);
        writer.WriteValueSafe(sync.BarrierRemaining);
        writer.WriteValueSafe(sync.CardName ?? "");
        writer.WriteValueSafe(sync.TargetSelf);
    }

    static ArchMagicSideSync ReadArchMagicSideSync(FastBufferReader reader)
    {
        var sync = new ArchMagicSideSync();
        reader.ReadValueSafe(out sync.RemainingTurns);
        reader.ReadValueSafe(out sync.BarrierRemaining);
        reader.ReadValueSafe(out sync.CardName);
        reader.ReadValueSafe(out sync.TargetSelf);
        return sync;
    }

    static void WriteSideStatus(FastBufferWriter writer, SideStatus s)
    {
        writer.WriteValueSafe(s.Hp);
        writer.WriteValueSafe(s.Mp);
        writer.WriteValueSafe(s.Gp);
    }

    static SideStatus ReadSideStatus(FastBufferReader reader)
    {
        var s = new SideStatus();
        reader.ReadValueSafe(out s.Hp);
        reader.ReadValueSafe(out s.Mp);
        reader.ReadValueSafe(out s.Gp);
        return s;
    }

    static void WriteSummonTurnEndEffects(FastBufferWriter writer, List<SummonTurnEndEffectEntry> effects)
    {
        int count = effects != null ? effects.Count : 0;
        writer.WriteValueSafe(count);
        for (int i = 0; i < count; i++)
            WriteSummonTurnEndEffectEntry(writer, effects[i]);
    }

    static void WriteSummonTurnEndEffectEntry(FastBufferWriter writer, SummonTurnEndEffectEntry entry)
    {
        writer.WriteValueSafe((byte)entry.Kind);
        writer.WriteValueSafe(entry.OwnerIsHostPlayer);
        writer.WriteValueSafe(entry.CardName ?? "");
        writer.WriteValueSafe(entry.VictimHandIndex);
        WriteStringList(writer, entry.DrawnCardNames);
        WriteStringList(writer, entry.DrawIceBarrierOriginalAssetNames);
    }

    static SummonTurnEndEffectsSync ReadSummonTurnEndEffectsSync(FastBufferReader reader)
    {
        var sync = new SummonTurnEndEffectsSync();
        reader.ReadValueSafe(out sync.TurnTag);
        reader.ReadValueSafe(out int count);
        sync.Effects = new List<SummonTurnEndEffectEntry>(count);
        for (int i = 0; i < count; i++)
            sync.Effects.Add(ReadSummonTurnEndEffectEntry(reader));
        return sync;
    }

    static SummonTurnEndEffectEntry ReadSummonTurnEndEffectEntry(FastBufferReader reader)
    {
        var entry = new SummonTurnEndEffectEntry();
        reader.ReadValueSafe(out byte kind);
        entry.Kind = (SummonTurnEndEffectKind)kind;
        reader.ReadValueSafe(out entry.OwnerIsHostPlayer);
        reader.ReadValueSafe(out entry.CardName);
        reader.ReadValueSafe(out entry.VictimHandIndex);
        entry.DrawnCardNames = ReadStringList(reader);
        entry.DrawIceBarrierOriginalAssetNames = ReadStringList(reader);
        return entry;
    }

    static void WriteShivaIceBarrierDrawEffectSync(FastBufferWriter writer, ShivaIceBarrierDrawEffectSync sync)
    {
        writer.WriteValueSafe(sync.SequenceId);
        writer.WriteValueSafe(sync.DrawerIsHostPlayer);
        writer.WriteValueSafe(sync.Transformed);
        writer.WriteValueSafe(sync.OriginalTemplateAssetName ?? string.Empty);
        writer.WriteValueSafe(sync.FinalTemplateAssetName ?? string.Empty);
    }

    static ShivaIceBarrierDrawEffectSync ReadShivaIceBarrierDrawEffectSync(FastBufferReader reader)
    {
        var sync = new ShivaIceBarrierDrawEffectSync();
        reader.ReadValueSafe(out sync.SequenceId);
        reader.ReadValueSafe(out sync.DrawerIsHostPlayer);
        reader.ReadValueSafe(out sync.Transformed);
        reader.ReadValueSafe(out sync.OriginalTemplateAssetName);
        reader.ReadValueSafe(out sync.FinalTemplateAssetName);
        return sync;
    }

    static void WriteMagicSealerEffectSync(FastBufferWriter writer, int turnTag, MagicSealerEffectSync sync)
    {
        writer.WriteValueSafe(turnTag);
        writer.WriteValueSafe(sync.VictimIsHostPlayer);
        writer.WriteValueSafe(sync.NoTarget);
        WriteStringList(writer, sync.DestroyedCardNames);
    }

    static MagicSealerEffectSync ReadMagicSealerEffectSync(FastBufferReader reader)
    {
        var sync = new MagicSealerEffectSync();
        reader.ReadValueSafe(out sync.TurnTag);
        reader.ReadValueSafe(out sync.VictimIsHostPlayer);
        reader.ReadValueSafe(out sync.NoTarget);
        sync.DestroyedCardNames = ReadStringList(reader);
        return sync;
    }

    static void WriteMagicFountainEffectSync(FastBufferWriter writer, int turnTag, MagicFountainEffectSync sync)
    {
        writer.WriteValueSafe(turnTag);
        writer.WriteValueSafe(sync.TargetIsHostPlayer);
        writer.WriteValueSafe(sync.NoTarget);
        WriteStringList(writer, sync.CardNames);
        WriteIntList(writer, sync.StartUses);
    }

    static MagicFountainEffectSync ReadMagicFountainEffectSync(FastBufferReader reader)
    {
        var sync = new MagicFountainEffectSync();
        reader.ReadValueSafe(out sync.TurnTag);
        reader.ReadValueSafe(out sync.TargetIsHostPlayer);
        reader.ReadValueSafe(out sync.NoTarget);
        sync.CardNames = ReadStringList(reader);
        sync.StartUses = ReadIntList(reader);
        return sync;
    }

    static void WriteArrowOfIndraEffectSync(FastBufferWriter writer, int turnTag, ArrowOfIndraEffectSync sync)
    {
        writer.WriteValueSafe(turnTag);
        writer.WriteValueSafe(sync.VictimIsHostPlayer);
        writer.WriteValueSafe(sync.NoTarget);
        WriteStringList(writer, sync.CardNames);
        WriteIntList(writer, sync.HandIndices);
    }

    static ArrowOfIndraEffectSync ReadArrowOfIndraEffectSync(FastBufferReader reader)
    {
        var sync = new ArrowOfIndraEffectSync();
        reader.ReadValueSafe(out sync.TurnTag);
        reader.ReadValueSafe(out sync.VictimIsHostPlayer);
        reader.ReadValueSafe(out sync.NoTarget);
        sync.CardNames = ReadStringList(reader);
        sync.HandIndices = ReadIntList(reader);
        return sync;
    }

    static void WriteThiefHoodEffectSync(FastBufferWriter writer, int turnTag, ThiefHoodEffectSync sync)
    {
        writer.WriteValueSafe(turnTag);
        writer.WriteValueSafe(sync.DefenderIsHostPlayer);
        writer.WriteValueSafe(sync.NoEffect);
        WriteStringList(writer, sync.StolenTemplateNames);
    }

    static ThiefHoodEffectSync ReadThiefHoodEffectSync(FastBufferReader reader)
    {
        var sync = new ThiefHoodEffectSync();
        reader.ReadValueSafe(out sync.TurnTag);
        reader.ReadValueSafe(out sync.DefenderIsHostPlayer);
        reader.ReadValueSafe(out sync.NoEffect);
        sync.StolenTemplateNames = ReadStringList(reader);
        return sync;
    }

    static void WriteOrbTempestDrawEffectSync(FastBufferWriter writer, int turnTag, OrbTempestDrawEffectSync sync)
    {
        writer.WriteValueSafe(turnTag);
        writer.WriteValueSafe(sync.DrawerIsHostPlayer);
        writer.WriteValueSafe(sync.Skipped);
        writer.WriteValueSafe(sync.DrawnCardName ?? string.Empty);
    }

    static OrbTempestDrawEffectSync ReadOrbTempestDrawEffectSync(FastBufferReader reader)
    {
        var sync = new OrbTempestDrawEffectSync();
        reader.ReadValueSafe(out sync.TurnTag);
        reader.ReadValueSafe(out sync.DrawerIsHostPlayer);
        reader.ReadValueSafe(out sync.Skipped);
        reader.ReadValueSafe(out sync.DrawnCardName);
        return sync;
    }

    static void Send(FastBufferWriter writer)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || nm.CustomMessagingManager == null)
        {
            Debug.LogWarning("[NetworkBattleBridge] Cannot send: no network session");
            return;
        }

        ulong target = nm.IsHost ? _remoteClientId : NetworkManager.ServerClientId;
        nm.CustomMessagingManager.SendNamedMessage(
            MessageName, target, writer, NetworkDelivery.ReliableSequenced);
    }

    static void OnMessageReceived(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out byte rawType);
        var type = (MsgType)rawType;

        switch (type)
        {
            case MsgType.Hello:
            {
                reader.ReadValueSafe(out int summonIndex);
                reader.ReadValueSafe(out int rp);
                reader.ReadValueSafe(out string name);
                SetRemoteClientId(senderClientId);
                var profile = new PeerProfile { SummonIndex = summonIndex, RankPoints = rp, PlayerName = name };
                Debug.Log($"[NetworkBattleBridge] Hello received: {name} (summon={summonIndex})");
                if (_helloWaiter == null || !_helloWaiter.TrySetResult(profile))
                    Debug.LogWarning("[NetworkBattleBridge] Hello received but nobody was waiting");
                break;
            }

            case MsgType.MatchConfig:
            {
                reader.ReadValueSafe(out int seed);
                reader.ReadValueSafe(out bool hostFirst);
                reader.ReadValueSafe(out int summonIndex);
                reader.ReadValueSafe(out int rp);
                reader.ReadValueSafe(out string name);
                var config = new MatchConfig
                {
                    Seed = seed,
                    HostGoesFirst = hostFirst,
                    HostProfile = new PeerProfile { SummonIndex = summonIndex, RankPoints = rp, PlayerName = name },
                };
                Debug.Log($"[NetworkBattleBridge] MatchConfig received (seed={seed}, hostFirst={hostFirst})");
                if (_configWaiter == null || !_configWaiter.TrySetResult(config))
                    Debug.LogWarning("[NetworkBattleBridge] MatchConfig received but nobody was waiting");
                break;
            }

            case MsgType.Attack:
            {
                var names = ReadStringList(reader);
                reader.ReadValueSafe(out bool targetSelf);
                var attack = new RemoteAttack { CardNames = names, TargetSelf = targetSelf };
                ReadEconomicPayload(reader, ref attack);
                Debug.Log(
                    $"[NetworkBattleBridge] Attack received ({names.Count} cards, targetSelf={targetSelf}, economic={attack.EconomicKind})");
                Dispatch(_attackQueue, ref _attackWaiter, attack);
                break;
            }

            case MsgType.Defense:
            {
                var names = ReadStringList(reader);
                Debug.Log($"[NetworkBattleBridge] Defense received ({names.Count} cards)");
                Dispatch(_defenseQueue, ref _defenseWaiter, names);
                break;
            }

            case MsgType.MagicalSword:
            {
                reader.ReadValueSafe(out bool paid);
                reader.ReadValueSafe(out int bonus);
                reader.ReadValueSafe(out int mpCost);
                Debug.Log($"[NetworkBattleBridge] MagicalSword choice received (paid={paid}, bonus={bonus})");
                Dispatch(_magicalSwordQueue, ref _magicalSwordWaiter,
                    new MagicalSwordChoice { Paid = paid, PowerBonus = bonus, MpCost = mpCost });
                break;
            }

            case MsgType.TributeBlood:
            {
                reader.ReadValueSafe(out int hpPaid);
                Debug.Log($"[NetworkBattleBridge] TributeBlood choice received (hpPaid={hpPaid})");
                Dispatch(_tributeBloodQueue, ref _tributeBloodWaiter,
                    new TributeBloodChoice { HpPaid = hpPaid });
                break;
            }

            case MsgType.Forfeit:
            {
                Debug.Log("[NetworkBattleBridge] Remote forfeit received");
                RemoteForfeitReceived?.Invoke();
                break;
            }

            case MsgType.ResolveState:
            {
                var sync = new ResolveStateSync();
                reader.ReadValueSafe(out sync.TurnTag);
                sync.Host = ReadSideStatus(reader);
                sync.Client = ReadSideStatus(reader);
                reader.ReadValueSafe(out sync.HostNearDeathCardName);
                reader.ReadValueSafe(out sync.ClientNearDeathCardName);
                Debug.Log($"[NetworkBattleBridge] ResolveState received (tag={sync.TurnTag})");
                Dispatch(_resolveStateQueue, ref _resolveStateWaiter, sync);
                break;
            }

            case MsgType.TurnReady:
            {
                reader.ReadValueSafe(out int tag);
                Debug.Log($"[NetworkBattleBridge] TurnReady received (tag={tag})");
                Dispatch(_turnReadyQueue, ref _turnReadyWaiter, tag);
                break;
            }

            case MsgType.TurnSync:
            {
                var sync = new TurnBoundarySync();
                reader.ReadValueSafe(out sync.TurnTag);
                reader.ReadValueSafe(out sync.HostOwnsNextTurn);
                sync.Host = ReadSideStatus(reader);
                sync.Client = ReadSideStatus(reader);
                reader.ReadValueSafe(out sync.HostSummonIndex);
                reader.ReadValueSafe(out sync.ClientSummonIndex);
                reader.ReadValueSafe(out sync.HostOwnTurnsEnded);
                reader.ReadValueSafe(out sync.ClientOwnTurnsEnded);
                sync.HostHand = ReadStringList(reader);
                sync.ClientHand = ReadStringList(reader);
                sync.HostArchMagic = ReadArchMagicSideSync(reader);
                sync.ClientArchMagic = ReadArchMagicSideSync(reader);
                Debug.Log($"[NetworkBattleBridge] TurnSync received (tag={sync.TurnTag}, hostNext={sync.HostOwnsNextTurn})");
                Dispatch(_turnSyncQueue, ref _turnSyncWaiter, sync);
                break;
            }

            case MsgType.SummonTurnEndEffects:
            {
                var sync = ReadSummonTurnEndEffectsSync(reader);
                Debug.Log($"[NetworkBattleBridge] SummonTurnEndEffects received (tag={sync.TurnTag}, count={sync.Effects?.Count ?? 0})");
                Dispatch(_summonTurnEndEffectsQueue, ref _summonTurnEndEffectsWaiter, sync);
                break;
            }

            case MsgType.MagicSealerEffect:
            {
                var sync = ReadMagicSealerEffectSync(reader);
                Debug.Log($"[NetworkBattleBridge] MagicSealerEffect received (tag={sync.TurnTag}, noTarget={sync.NoTarget})");
                Dispatch(_magicSealerEffectQueue, ref _magicSealerEffectWaiter, sync);
                break;
            }

            case MsgType.MagicFountainEffect:
            {
                var sync = ReadMagicFountainEffectSync(reader);
                Debug.Log($"[NetworkBattleBridge] MagicFountainEffect received (tag={sync.TurnTag}, noTarget={sync.NoTarget})");
                Dispatch(_magicFountainEffectQueue, ref _magicFountainEffectWaiter, sync);
                break;
            }

            case MsgType.ArrowOfIndraEffect:
            {
                var sync = ReadArrowOfIndraEffectSync(reader);
                Debug.Log($"[NetworkBattleBridge] ArrowOfIndraEffect received (tag={sync.TurnTag}, noTarget={sync.NoTarget})");
                Dispatch(_arrowOfIndraEffectQueue, ref _arrowOfIndraEffectWaiter, sync);
                break;
            }

            case MsgType.ShiningBarrierApplied:
            {
                reader.ReadValueSafe(out int turnTag);
                Debug.Log($"[NetworkBattleBridge] ShiningBarrierApplied received (tag={turnTag})");
                ShiningBarrierDefenseFlow.ApplyForceNoneFromNetwork();
                break;
            }

            case MsgType.ThiefHoodEffect:
            {
                var sync = ReadThiefHoodEffectSync(reader);
                Debug.Log($"[NetworkBattleBridge] ThiefHoodEffect received (tag={sync.TurnTag}, noEffect={sync.NoEffect})");
                Dispatch(_thiefHoodEffectQueue, ref _thiefHoodEffectWaiter, sync);
                break;
            }

            case MsgType.OrbTempestDrawEffect:
            {
                var sync = ReadOrbTempestDrawEffectSync(reader);
                Debug.Log($"[NetworkBattleBridge] OrbTempestDrawEffect received (tag={sync.TurnTag}, skipped={sync.Skipped})");
                Dispatch(_orbTempestDrawEffectQueue, ref _orbTempestDrawEffectWaiter, sync);
                break;
            }

            case MsgType.ShivaIceBarrierDrawEffect:
            {
                var sync = ReadShivaIceBarrierDrawEffectSync(reader);
                Debug.Log($"[NetworkBattleBridge] ShivaIceBarrierDrawEffect received (seq={sync.SequenceId}, transformed={sync.Transformed})");
                Dispatch(_shivaIceBarrierDrawEffectQueue, ref _shivaIceBarrierDrawEffectWaiter, sync);
                break;
            }

            case MsgType.HandReload:
            {
                reader.ReadValueSafe(out int count);
                var indices = new List<int>(count);
                for (int i = 0; i < count; i++)
                {
                    reader.ReadValueSafe(out int index);
                    indices.Add(index);
                }
                Debug.Log($"[NetworkBattleBridge] HandReload received ({count} slots)");
                RemoteHandReloadReceived?.Invoke(indices);
                break;
            }

            case MsgType.HandRoster:
            {
                var sync = new HandRosterSync();
                reader.ReadValueSafe(out sync.HasOwn);
                if (sync.HasOwn)
                {
                    reader.ReadValueSafe(out sync.OwnRevision);
                    reader.ReadValueSafe(out sync.OwnIdentityRevision);
                    sync.OwnSlots = ReadHandRosterSlots(reader);
                }

                reader.ReadValueSafe(out sync.HasMirror);
                if (sync.HasMirror)
                {
                    reader.ReadValueSafe(out sync.MirrorRevision);
                    reader.ReadValueSafe(out sync.ObservedPeerIdentityRevision);
                    sync.MirrorSlots = ReadHandRosterSlots(reader);
                }

                HandRosterReceived?.Invoke(sync);
                break;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            case MsgType.DebugInjectCard:
            {
                reader.ReadValueSafe(out string cardName);
                reader.ReadValueSafe(out bool targetIsHostPlayer);
                Debug.Log($"[NetworkBattleBridge] DebugInjectCard received ({cardName}, hostPlayer={targetIsHostPlayer})");
                OnlineDebugInjectReceived?.Invoke(cardName, targetIsHostPlayer);
                break;
            }

            case MsgType.DebugInjectCardRequest:
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsHost)
                {
                    Debug.LogWarning("[NetworkBattleBridge] DebugInjectCardRequest ignored (not host)");
                    break;
                }

                reader.ReadValueSafe(out string cardName);
                reader.ReadValueSafe(out bool targetIsHostPlayer);
                Debug.Log($"[NetworkBattleBridge] DebugInjectCardRequest received ({cardName}, hostPlayer={targetIsHostPlayer})");
                OnlineDebugInjectReceived?.Invoke(cardName, targetIsHostPlayer);
                SendDebugInjectCard(cardName, targetIsHostPlayer);
                break;
            }
#endif

            default:
                Debug.LogWarning($"[NetworkBattleBridge] Unknown message type {rawType}");
                break;
        }
    }
}
