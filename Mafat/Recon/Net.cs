using System;
using System.Collections.Generic;
using Mirage;
using Mirage.Serialization;
using NuclearOption.Networking;
using Mafat.Core;
using UnityEngine;

namespace Mafat
{
    public struct ReconMessage { public byte[] Data; }

    /// <summary>Host → own team: where each drone circles; burning Fireflies go to everyone. Only players who said hello get messages.</summary>
    internal static class Net
    {
        private const int MaxBytes = 256;
        private const float HelloWait = 15f;
        private static bool ready;
        private static MessageHandler? serverHandler, clientHandler;
        private static INetworkPlayer? helloTo;
        private static float helloTime, nextSend;
        private static bool answered, warned;
        private static readonly HashSet<INetworkPlayer> modded = new HashSet<INetworkPlayer>();
        private static readonly Dictionary<INetworkPlayer, float> firstSeen = new Dictionary<INetworkPlayer, float>();

        private static void EnsureSerializers()
        {
            if (ready) return;
            Writer<ReconMessage>.Write = (w, m) =>
            {
                w.WriteInt32(m.Data.Length);
                w.WriteBytes(m.Data, 0, m.Data.Length);
            };
            Reader<ReconMessage>.Read = r =>
            {
                int n = r.ReadInt32();
                if (n < 0 || n > MaxBytes) throw new FormatException("message too large");
                var d = new byte[n];
                r.ReadBytes(d, 0, n);
                return new ReconMessage { Data = d };
            };
            MessagePacker.RegisterMessage<ReconMessage>();
            ready = true;
        }

        public static void Tick()
        {
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null) return;
            EnsureSerializers();
            var server = nm.Server;
            bool hosting = server != null && server.Active;
            // Mirage makes a new MessageHandler for every session.
            if (hosting && server!.MessageHandler != null && !ReferenceEquals(serverHandler, server.MessageHandler))
            {
                serverHandler = server.MessageHandler;
                serverHandler.RegisterHandler<ReconMessage>(OnServer, false);
                modded.Clear();
                firstSeen.Clear();
            }
            var client = nm.Client;
            if (!hosting && client != null && client.Active && client.MessageHandler != null)
            {
                if (!ReferenceEquals(clientHandler, client.MessageHandler))
                {
                    clientHandler = client.MessageHandler;
                    clientHandler.RegisterHandler<ReconMessage>(OnClient, false);
                }
                Hello(client);
            }
            else if (client == null || !client.Active) helloTo = null;

            if (!hosting || Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 1f;
            SendDrones(server!);
            CheckPlayers(server!);
        }

        // ---- joined player ----

        private static void Hello(NetworkClient client)
        {
            if (client.Player == null || !client.Player.IsAuthenticated) return;
            if (!ReferenceEquals(helloTo, client.Player))
            {
                helloTo = client.Player;
                helloTime = Time.unscaledTime;
                answered = warned = false;
                client.Player.Send(new ReconMessage { Data = Wire.Hello(false) });
            }
            if (answered || warned || Time.unscaledTime - helloTime < HelloWait || !GameManager.GetLocalAircraft(out _)) return;
            warned = true;
            Plugin.Say("This host doesn't have the Mafat Planes & Weapons Pack: don't load its weapons here", 10);
            Plugin.Log.LogWarning("[Net] the host did not answer: no Mafat Planes & Weapons Pack there");
        }

        private static void OnClient(INetworkPlayer _, ReconMessage msg)
        {
            var d = msg.Data;
            if (d.Length == 2 && d[0] == (byte)MsgKind.HelloReply)
            {
                answered = true;
                if (d[1] != Wire.Version) Plugin.Say("Mafat Planes & Weapons Pack: the host has a different version", 10);
            }
            else if (Wire.TryDrone(d, out var info)) TeamMap.Receive(info);
        }

        // ---- host ----

        internal static void SendToHost(byte[] data)
        {
            var nm = NetworkManagerNuclearOption.i;
            if (nm == null) return;
            EnsureSerializers();
            if (nm.Server != null && nm.Server.Active)
            {
                if (Wire.TryDragon(data, out _, out _)) DragonLaunches.Receive(nm.Server.LocalPlayer, data);
                return;
            }
            nm.Client?.Player?.Send(new ReconMessage { Data = data });
        }

        private static void OnServer(INetworkPlayer from, ReconMessage msg)
        {
            var d = msg.Data;
            if (Wire.TryDragon(d, out _, out _))
            {
                DragonLaunches.Receive(from, d);
                return;
            }
            if (d.Length != 2 || d[0] != (byte)MsgKind.Hello) return;
            from.Send(new ReconMessage { Data = Wire.Hello(true) });
            if (d[1] == Wire.Version) modded.Add(from);
        }

        private static void SendDrones(NetworkServer server)
        {
            GameManager.GetLocalHQ(out var myHq);
            foreach (var b in ReconBrain.All.Values)
            {
                if (b == null || b.Drone == null || b.Drone.disabled) continue;
                Share(b.Drone, new DroneInfo
                {
                    Id = b.Drone.persistentID.Id, State = b.State, X = b.Centre.x, Z = b.Centre.z, Radius = Plugin.Radius, Footprint = Plugin.Footprint
                }, myHq);
            }
            foreach (var b in StrikeBrain.All.Values)
            {
                if (b == null || b.Over || b.Drone == null || b.Drone.disabled) continue;
                Share(b.Drone, new DroneInfo { Id = b.Drone.persistentID.Id, X = b.Place.x, Z = b.Place.z, Radius = 1f, Footprint = 1f, Strike = true }, myHq);
            }
            foreach (var h in HornetSeeker.All)
            {
                if (h == null || h.Missile == null || h.Missile.disabled) continue;
                Share(h.Missile, new DroneInfo
                {
                    Id = h.Missile.persistentID.Id, X = h.Point.x, Z = h.Point.z, Radius = Hornet.SearchRadius, Footprint = 1f, Hornet = true, TimeLeft = h.Task.TimeLeft
                }, myHq);
            }
            foreach (var f in FireflySeeker.All)
            {
                if (f == null || f.Missile == null || f.Missile.disabled) continue;
                Share(f.Missile, new DroneInfo
                {
                    Id = f.Missile.persistentID.Id, State = f.Task.Burning ? DroneState.OnStation : DroneState.Transit,
                    X = f.Point.x, Z = f.Point.z, Radius = Firefly.Radius, Footprint = 1f, Flare = true, TimeLeft = f.Task.TimeLeft
                }, myHq, f.Task.Burning);
            }
        }

        /// <param name="everyone">also the other side, marked as not theirs</param>
        private static void Share(Unit unit, DroneInfo info, FactionHQ? myHq, bool everyone = false)
        {
            if (unit.NetworkHQ == null) return;
            var other = info;
            other.Enemy = true;
            if (myHq != null && myHq == unit.NetworkHQ) TeamMap.Receive(info);
            else if (myHq != null && everyone) TeamMap.Receive(other);
            byte[]? data = null, otherData = null;
            foreach (var conn in modded)
            {
                if (!conn.IsAuthenticated || !conn.TryGetPlayer<Player>(out var p) || p.HQ == null) continue;
                bool own = p.HQ == unit.NetworkHQ;
                if (own) conn.Send(new ReconMessage { Data = data ??= Wire.Drone(info) });
                else if (everyone) conn.Send(new ReconMessage { Data = otherData ??= Wire.Drone(other) });
            }
        }

        private static void CheckPlayers(NetworkServer server)
        {
            var here = new HashSet<INetworkPlayer>(server.AllPlayers);
            modded.RemoveWhere(p => !here.Contains(p));
            foreach (var gone in new List<INetworkPlayer>(firstSeen.Keys)) if (!here.Contains(gone)) firstSeen.Remove(gone);
            foreach (var conn in here)
            {
                if (conn == null || ReferenceEquals(conn, server.LocalPlayer) || !conn.IsAuthenticated || modded.Contains(conn)) continue;
                if (!firstSeen.TryGetValue(conn, out var since)) { firstSeen[conn] = Time.unscaledTime; continue; }
                if (since < 0 || Time.unscaledTime - since < HelloWait || !conn.TryGetPlayer<Player>(out var p)) continue;
                firstSeen[conn] = -1; // say it once
                var name = p.GetDisplayName(PlayerNameContext.Other);
                Plugin.Say($"{name} doesn't have this Mafat Planes & Weapons Pack version: its weapons can cause errors for them", 10);
                Plugin.Log.LogWarning($"[Net] {name} has no Mafat Planes & Weapons Pack, or another version");
            }
        }
    }
}
