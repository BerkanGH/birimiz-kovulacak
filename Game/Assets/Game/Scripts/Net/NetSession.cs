using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using Unity.Netcode;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Network transport for the rules contract. Spawned by the host; every message is a LineCodec payload.
    /// Clients only send requests (actions, ready flag). The host sends each client its own filtered view,
    /// its own events and results — never a shared "everything" snapshot.
    /// </summary>
    public sealed class NetSession : NetworkBehaviour
    {
        public static NetSession Instance { get; private set; }
        /// <summary>v3 host (null on clients).</summary>
        public HostLineController LineHost { get; private set; }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            // v3 client plumbing (the host's own client goes through the same path).
            LineClient.Transport = req => SubmitLineRpc(LineCodec.EncodeAction(req));
            LineClient.ReadyTransport = SetReady;
            LineClient.MessageResyncTransport = seq => RequestMessagesRpc(seq);
            LineClient.RematchTransport = want => SetRematchRpc(want);
            LineClient.TelemetryConsentTransport = (consent, id) => SetTelemetryConsentRpc(consent, id ?? "");
            MeetingGaze.Transport = (yaw, pitch) => GazeRpc(unchecked((byte)yaw), unchecked((byte)pitch));
            RoomSync.Transport = packet => RoomPoseRpc(packet);
            RoomSync.CommandTransport = packet => RoomCmdRpc(packet);
            BotSpeech.Transport = packet => BotTalkRpc(packet);
            LineClient.Clock = () => NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Time : Time.realtimeSinceStartupAsDouble;
            if (IsServer)
            {
                LineHost = ConnectionManager.I.LineHost;
                LineHost?.Attach(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
            {
                Instance = null;
                LineClient.Transport = null;
                LineClient.ReadyTransport = null;
                LineClient.MessageResyncTransport = null;
                LineClient.RematchTransport = null;
                LineClient.TelemetryConsentTransport = null;
                MeetingGaze.Transport = null;
                MeetingGaze.Clear();
                RoomSync.Transport = null;
                RoomSync.CommandTransport = null;
                RoomSync.Clear();
                BotSpeech.Transport = null;
            }
        }

        // ---------------------------------------------------------------- v5 step 3a: shared gaze (presentation only)

        /// <summary>Where I look at the meeting table (degrees relative to my seat); unreliable, ~8 Hz.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        void GazeRpc(byte yaw, byte pitch, RpcParams rpcParams = default)
        {
            LineHost?.OnGaze(rpcParams.Receive.SenderClientId, unchecked((sbyte)yaw), unchecked((sbyte)pitch));
        }

        /// <summary>Everyone's gaze (humans and the host's bots), packed by <see cref="MeetingGaze.Pack"/>.</summary>
        public void BroadcastGaze(byte[] packet) { GazeAllRpc(packet); }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
        void GazeAllRpc(byte[] packet)
        {
            Safe(() => MeetingGaze.Apply(packet), "gaze");
        }

        // ---------------------------------------------------------------- shared rooms: walking (docs/V6_SHARED_ROOMS.md)

        /// <summary>My pose in a shared room (room-local position, look, what my hands do); unreliable, 15 Hz.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        void RoomPoseRpc(byte[] packet, RpcParams rpcParams = default)
        {
            LineHost?.OnRoomPose(rpcParams.Receive.SenderClientId, packet);
        }

        /// <summary>Host: one person's roommates (never the other rooms); the host's own client gets it directly.</summary>
        public void SendRoomPoses(ulong clientId, byte[] packet)
        {
            if (NetworkManager != null && clientId == NetworkManager.LocalClientId) { Safe(() => RoomSync.Apply(packet), "rooms"); return; }
            RoomPosesToRpc(packet, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
        void RoomPosesToRpc(byte[] packet, RpcParams rpcParams)
        {
            Safe(() => RoomSync.Apply(packet), "rooms");
        }

        /// <summary>A person's command in a shared room (pick up, put down, throw, use); reliable.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void RoomCmdRpc(byte[] packet, RpcParams rpcParams = default)
        {
            LineHost?.OnRoomCommand(rpcParams.Receive.SenderClientId, packet);
        }

        /// <summary>Host: a room's state (vault, camera, items, chairs) for one member; unreliable, 15 Hz.</summary>
        public void SendRoomState(ulong clientId, byte[] packet)
        {
            if (NetworkManager != null && clientId == NetworkManager.LocalClientId) { Safe(() => RoomSync.ApplyState(packet), "roomstate"); return; }
            RoomStateToRpc(packet, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
        void RoomStateToRpc(byte[] packet, RpcParams rpcParams)
        {
            Safe(() => RoomSync.ApplyState(packet), "roomstate");
        }

        /// <summary>Host: a noise / effect in a room for one member; reliable.</summary>
        public void SendRoomFx(ulong clientId, byte[] packet)
        {
            if (NetworkManager != null && clientId == NetworkManager.LocalClientId) { Safe(() => RoomSync.ApplyFx(packet), "roomfx"); return; }
            RoomFxToRpc(packet, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void RoomFxToRpc(byte[] packet, RpcParams rpcParams)
        {
            Safe(() => RoomSync.ApplyFx(packet), "roomfx");
        }

        // ---------------------------------------------------------------- v5 bot talk (presentation only)

        /// <summary>A bot's phone line, or a question to a bot (docs/V5_BOT_TALK.md); the host forwards it to the other end of the call.</summary>
        [Rpc(SendTo.Server, RequireOwnership = false)]
        void BotTalkRpc(byte[] packet, RpcParams rpcParams = default)
        {
            LineHost?.OnBotTalk(rpcParams.Receive.SenderClientId, packet);
        }

        /// <summary>Host: a bot talk packet for one client (the host's own client gets it directly).</summary>
        public void SendBotTalk(ulong clientId, byte[] packet)
        {
            if (NetworkManager != null && clientId == NetworkManager.LocalClientId) { Safe(() => BotSpeech.Receive(packet), "bottalk"); return; }
            BotTalkToRpc(packet, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void BotTalkToRpc(byte[] packet, RpcParams rpcParams)
        {
            Safe(() => BotSpeech.Receive(packet), "bottalk");
        }

        // ---------------------------------------------------------------- client -> host

        public void SetReady(bool ready) { SetReadyRpc(ready); }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        void SetReadyRpc(bool ready, RpcParams rpcParams = default)
        {
            LineHost?.SetReady(rpcParams.Receive.SenderClientId, ready);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        void SubmitLineRpc(byte[] payload, RpcParams rpcParams = default)
        {
            LineHost?.OnClientRequest(rpcParams.Receive.SenderClientId, payload);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        void RequestMessagesRpc(long afterSeq, RpcParams rpcParams = default)
        {
            LineHost?.ResyncMessages(rpcParams.Receive.SenderClientId, afterSeq);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        void SetRematchRpc(bool want, RpcParams rpcParams = default)
        {
            LineHost?.SetRematch(rpcParams.Receive.SenderClientId, want);
        }

        /// <summary>Analytics consent (0..3) and pseudonymous id of the sender; never names or device ids.</summary>
        [Rpc(SendTo.Server, RequireOwnership = false)]
        void SetTelemetryConsentRpc(int consent, string anonymousId, RpcParams rpcParams = default)
        {
            LineHost?.OnTelemetryConsent(rpcParams.Receive.SenderClientId, consent, anonymousId);
        }

        // ---------------------------------------------------------------- host -> client(s)

        public void SendLineWelcome(ulong clientId, LineWelcome welcome, string configJson)
        {
            LineWelcomeRpc(LineCodec.EncodeWelcome(welcome), configJson ?? "", RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        public void BroadcastLineLobby(LineLobbyView lobby) { LineLobbyRpc(LineCodec.EncodeLobby(lobby)); }

        public void SendLineView(ulong clientId, byte[] payload) { LineViewRpc(payload, RpcTarget.Single(clientId, RpcTargetUse.Temp)); }

        public void SendLineEvents(ulong clientId, List<LineEvent> events)
        {
            if (events.Count == 0) return;
            LineEventsRpc(LineCodec.EncodeEvents(events), RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        /// <summary>Free-text messages for one client (their own; never broadcast as a shared snapshot).</summary>
        public void SendLineMessages(ulong clientId, int weekId, List<LineMessage> messages)
        {
            if (messages == null || messages.Count == 0) return;
            LineMessagesRpc(weekId, LineCodec.EncodeMessages(messages), RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        public void SendLineResult(ulong clientId, LineActionResult result)
        {
            LineResultRpc(LineCodec.EncodeResult(result), RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void LineWelcomeRpc(byte[] payload, string configJson, RpcParams rpcParams)
        {
            Safe(() => LineClient.I.ApplyWelcome(LineCodec.DecodeWelcome(payload), configJson), "welcome");
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        void LineLobbyRpc(byte[] payload)
        {
            Safe(() => LineClient.I.ApplyLobby(LineCodec.DecodeLobby(payload)), "lobby");
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void LineViewRpc(byte[] payload, RpcParams rpcParams)
        {
            Safe(() => LineClient.I.ApplyView(LineCodec.DecodeView(payload)), "view");
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void LineEventsRpc(byte[] payload, RpcParams rpcParams)
        {
            Safe(() => LineClient.I.ApplyEvents(LineCodec.DecodeEvents(payload)), "events");
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void LineMessagesRpc(int weekId, byte[] payload, RpcParams rpcParams)
        {
            Safe(() => LineClient.I.ApplyMessages(weekId, LineCodec.DecodeMessages(payload)), "messages");
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void LineResultRpc(byte[] payload, RpcParams rpcParams)
        {
            Safe(() => LineClient.I.ApplyResult(LineCodec.DecodeResult(payload)), "result");
        }

        static void Safe(Action a, string what)
        {
            try { a(); }
            catch (FormatException e)
            {
                Debug.LogError("[Net] Incompatible " + what + " payload: " + e.GetType().Name);
                if (LineClient.I != null) LineClient.I.StatusKey = "net.incompatible";
            }
            catch (Exception e) { Debug.LogException(e); HostTelemetryBridge.TechnicalFailure("rpc_decode", e); }
        }
    }
}
