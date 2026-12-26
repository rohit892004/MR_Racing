using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Multiplayer;
using Unity.Services.Qos;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// The relays and the list of rooms in Unity's cloud. The cloud gives each headset a number, without a name, an e-mail or an
    /// account. It has relays all over the world, and the server's headset takes the nearest one. This needs a project that is
    /// linked to Unity's cloud. There are no secrets in here.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Unity Relay")]
    public sealed class UnityRelay : RelayRooms
    {
        // All these are seconds. The cloud answers one question a second and not more.
        const float LookEvery = 2.6f;
        const float LookForOneEvery = 1.4f;
        const float LookAsServerEvery = 4f;
        const float LookAfterMoveEvery = 2f;
        const float TellAtMostEvery = 1.5f;
        const float BeatEvery = 9f;
        const float NewsEvery = 4.5f;
        const float TryAgainAfter = 5f;
        const float LongestWait = 9f;

        // So many can knock at the door at the same time, besides the players.
        const int Knocking = 3;
        const int MostListed = 20;

        Finder finder;
        bool isSigningIn;
        bool hasMeasured;
        float signInAt;
        string trouble = "";
        string region;
        double trip = 0.08;
        bool onlyWeb;
        bool isLooking;
        float lookAt;
        ServerCard card;
        string way;
        string lobby;
        string told;
        bool isTelling;
        float tellAt;
        float beatAt;
        float newsAt;
        int news;
        int roomNumber;

        // The last news from every headset in the list, and since when it is there. When it changed from one look to the next, the
        // headset surely was still there at the look before.
        readonly Dictionary<ulong, (string news, float at, float seenAt, float provenAt)> heard = new Dictionary<ulong, (string, float, float, float)>();

        /// <summary>With another name here this program is another player. For tests with several on one computer.</summary>
        public string Profile { get; set; } = "";

        public override bool IsReady => UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn;
        public override string Trouble => IsReady ? "" : trouble;

        // Remembered here, because asking the cloud would mean talking to it.
        const string Known = "RoomRacer.online.known";

        public override bool IsKnown => PlayerPrefs.GetInt(Known, 0) != 0;

        public override async void Forget(Action<bool> done)
        {
            bool worked = false;
            try
            {
                await EnterAsync();
                await AuthenticationService.Instance.DeleteAccountAsync();
                PlayerPrefs.DeleteKey(Known);
                PlayerPrefs.Save();
                worked = true;
                Log("cloud: the number is deleted");
            }
            catch (Exception error)
            {
                Log($"cloud: the number is not deleted, {error.GetType().Name}: {error.Message}");
            }
            done(worked);
        }

        public override void LookFor(Finder newFinder)
        {
            finder = newFinder;
            lookAt = signInAt = 0f;
        }

        void Update()
        {
            if (finder == null && card == null) return;
            float time = Time.unscaledTime;
            if (!IsReady)
            {
                if (!isSigningIn && time >= signInAt) SignIn();
                return;
            }

            // Whoever is in a room doesn't need the list. Only its server looks whether somebody else has the same room.
            if (finder != null && !isLooking && time >= lookAt && (!finder.IsQuiet || card != null)) Look(finder);
            if (card != null && !isTelling && time >= tellAt) TellCloud();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Close();
        }

        // ---- who is this

        async void SignIn()
        {
            isSigningIn = true;
            try
            {
                await EnterAsync();
                trouble = "";
                Log("cloud: signed in");
                if (!hasMeasured) await Measure();
            }
            catch (Exception error)
            {
                trouble = Application.internetReachability == NetworkReachability.NotReachable ? "There is no internet." : "The rooms on the internet can't be reached right now.";
                signInAt = Time.unscaledTime + TryAgainAfter;
                Log($"cloud: not signed in, {error.GetType().Name}: {error.Message}");
            }
            isSigningIn = false;
        }

        // The first time the cloud makes up a number. After that it is the same one again.
        async Task EnterAsync()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
                if (Profile.Length > 0) options.SetProfile(Profile);
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            PlayerPrefs.SetInt(Known, 1);
            PlayerPrefs.Save();
        }

        // Which relay is the nearest? And do the game's messages get there? Some networks only let web pages through.
        async Task Measure()
        {
            try
            {
                IList<IQosAnnotatedResult> results = await QosService.Instance.GetSortedRelayQosResultsAsync(null);
                foreach (IQosAnnotatedResult one in results)
                {
                    if (one.PacketLossPercent > 0.5f) continue;
                    region = one.Region;
                    trip = one.AverageLatencyMs * 0.001;
                    break;
                }
                onlyWeb = results.Count > 0 && region == null;
                Log($"cloud: nearest relay {region ?? "unknown"}, {trip * 1000.0:0} ms, only web {onlyWeb}");
            }
            catch (Exception error)
            {
                // Then the cloud chooses one.
                Log($"cloud: no distances, {error.GetType().Name}: {error.Message}");
            }
            hasMeasured = true;
        }

        // ---- a place on a relay

        // Only rooms of the same kind are found.
        string Kind => ServerCard.Version + Circle;

        public override RelayPlace Open()
        {
            var place = new RelayPlace();
            Find(place, null);
            return place;
        }

        public override RelayPlace Join(string code)
        {
            var place = new RelayPlace();
            Find(place, code);
            return place;
        }

        async void Find(RelayPlace place, string code)
        {
            try
            {
                float until = Time.realtimeSinceStartup + LongestWait;
                while (!IsReady || !hasMeasured)
                {
                    if (trouble.Length > 0 || Time.realtimeSinceStartup > until) throw new TimeoutException("not signed in");
                    if (!isSigningIn && !IsReady) SignIn();
                    await Awaitable.NextFrameAsync();
                }
                RelayProtocol protocol = onlyWeb ? RelayProtocol.WSS : RelayProtocol.DTLS;
                if (code == null)
                {
                    Allocation mine = await RelayService.Instance.CreateAllocationAsync(Room.MostPlayers - 1 + Knocking, region);
                    string found = await RelayService.Instance.GetJoinCodeAsync(mine.AllocationId);
                    place.Succeed(mine.ToRelayServerData(protocol), found);
                    Log($"cloud: has a place on the relay in {mine.Region}, {protocol}");
                }
                else
                {
                    JoinAllocation theirs = await RelayService.Instance.JoinAllocationAsync(code);
                    place.Succeed(theirs.ToRelayServerData(protocol), code);
                    Log($"cloud: goes through the relay in {theirs.Region}, {protocol}");
                }
            }
            catch (RelayServiceException error) when (error.Reason == RelayExceptionReason.JoinCodeNotFound || error.Reason == RelayExceptionReason.AllocationNotFound || error.Reason == RelayExceptionReason.EntityNotFound)
            {
                place.Fail(Refusal.NoSuchRoom);
            }
            catch (Exception error)
            {
                Log($"cloud: no relay, {error.GetType().Name}: {error.Message}");
                place.Fail(Refusal.NoCloud);
            }
        }

        // ---- the list of rooms

        async void Look(Finder to)
        {
            isLooking = true;
            (int code, ulong room) = to.Wanted;

            // A room that has just moved here can be somewhere else too.
            float again = card != null ? card.rooms[0].epoch > 0 ? LookAfterMoveEvery : LookAsServerEvery : room != 0 || code != 0 ? LookForOneEvery : LookEvery;
            try
            {
                var filters = new List<QueryFilter> { new QueryFilter(QueryFilter.FieldOptions.S3, Kind, QueryFilter.OpOptions.EQ) };
                if (room != 0) filters.Add(new QueryFilter(QueryFilter.FieldOptions.S2, Spell(room), QueryFilter.OpOptions.EQ));
                else if (code != 0) filters.Add(new QueryFilter(QueryFilter.FieldOptions.S1, Spell(code), QueryFilter.OpOptions.EQ));
                else filters.Add(new QueryFilter(QueryFilter.FieldOptions.N1, "0", QueryFilter.OpOptions.GT));
                QueryResponse answer = await LobbyService.Instance.QueryLobbiesAsync(new QueryLobbiesOptions
                {
                    Count = MostListed, Filters = filters, Order = new List<QueryOrder> { new QueryOrder(false, QueryOrder.FieldOptions.LastUpdated) },
                });
                if (to == finder) Hand(answer.Results, to);
            }
            catch (Exception error)
            {
                again = TryAgainAfter;
                Log($"cloud: no list, {error.GetType().Name}: {error.Message}");
            }
            isLooking = false;
            lookAt = Time.unscaledTime + again;
        }

        // A room that moved to another headset is in the list twice for a while. The newer one is right.
        void Hand(List<Lobby> lobbies, Finder to)
        {
            float now = Time.unscaledTime;
            var newest = new Dictionary<ulong, (ServerCard card, string way)>();
            foreach (Lobby one in lobbies)
            {
                if (one.Data == null || !one.Data.TryGetValue("card", out DataObject text) || !one.Data.TryGetValue("way", out DataObject there)) continue;
                ServerCard found = Read(text.Value);

                // A server that looks for another one with the same room doesn't have to find itself.
                if (found == null || string.IsNullOrEmpty(there.Value) || card != null && found.id == card.id) continue;
                string latest = one.Data.TryGetValue("news", out DataObject number) ? number.Value : "";
                if (!heard.TryGetValue(found.id, out (string news, float at, float seenAt, float provenAt) before)) heard[found.id] = (latest, now, now, float.NegativeInfinity);
                else if (before.news != latest) heard[found.id] = (latest, now, now, before.seenAt);
                else heard[found.id] = (latest, before.at, now, before.provenAt);
                RoomCard room = found.rooms[0];
                if (newest.TryGetValue(room.id, out (ServerCard card, string way) known) && known.card.rooms[0].epoch >= room.epoch) continue;
                newest[room.id] = (found, there.Value);
            }

            // There and back, and the other player is about as far from the relay as this one.
            foreach ((ServerCard found, string there) in newest.Values) to.Hear(found, there, trip * 2.0, now - heard[found.id].at, now - heard[found.id].provenAt);
        }

        // Anybody could write something into the list, so it is checked like every other message.
        static ServerCard Read(string text)
        {
            try
            {
                byte[] bytes = Convert.FromBase64String(text);
                return FinderPackets.ReadAnswer(bytes, bytes.Length, out _, out ServerCard found) && found.version == ServerCard.Version && found.rooms.Count == 1 ? found : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        static string Spell(ulong room) => room.ToString("x16");
        static string Spell(int code) => code.ToString("000000");

        // ---- this headset's own room in the list

        public override void Tell(ServerCard newCard, string newWay)
        {
            if (newCard.rooms.Count == 0) return;
            card = newCard;
            way = newWay;
        }

        async void TellCloud()
        {
            isTelling = true;
            int number = roomNumber;
            float again = TellAtMostEvery;
            try
            {
                RoomCard room = card.rooms[0];
                string text = Convert.ToBase64String(FinderPackets.Answer(card, 0, 0, room.id, FinderPackets.AskLength));
                if (lobby == null || text != told || Time.unscaledTime >= newsAt)
                {
                    // The others see from the number that this headset is still there.
                    newsAt = Time.unscaledTime + NewsEvery;
                    news++;
                    int free = room.plan.isPrivate ? 0 : Room.MostPlayers - room.players;
                    DataObject Public(string value, DataObject.IndexOptions index = default) => new DataObject(DataObject.VisibilityOptions.Public, value, index);
                    var data = new Dictionary<string, DataObject>
                    {
                        ["card"] = Public(text), ["way"] = Public(way), ["code"] = Public(Spell(room.code), DataObject.IndexOptions.S1), ["room"] = Public(Spell(room.id), DataObject.IndexOptions.S2),
                        ["version"] = Public(Kind, DataObject.IndexOptions.S3), ["free"] = Public(free.ToString(), DataObject.IndexOptions.N1),
                        ["news"] = Public(news.ToString()),
                    };
                    if (lobby != null) await LobbyService.Instance.UpdateLobbyAsync(lobby, new UpdateLobbyOptions { Data = data });
                    else
                    {
                        Lobby made = await LobbyService.Instance.CreateLobbyAsync("Room Racer", Room.MostPlayers, new CreateLobbyOptions { IsPrivate = false, Data = data });
                        if (number == roomNumber)
                        {
                            lobby = made.Id;
                            Log($"cloud: room {room.code} is in the list");
                        }
                        else Delete(made.Id);
                    }
                    told = text;
                }
                if (Time.unscaledTime >= beatAt && lobby != null)
                {
                    // Without this, the cloud takes the room out of the list after half a minute.
                    beatAt = Time.unscaledTime + BeatEvery;
                    await LobbyService.Instance.SendHeartbeatPingAsync(lobby);
                }
            }
            catch (Exception error)
            {
                again = TryAgainAfter;
                if (error is LobbyServiceException service && (service.Reason == LobbyExceptionReason.LobbyNotFound || service.Reason == LobbyExceptionReason.EntityNotFound)) lobby = null;
                Log($"cloud: the list doesn't take the room, {error.GetType().Name}: {error.Message}");
            }
            isTelling = false;
            tellAt = Time.unscaledTime + again;
        }

        public override void Close()
        {
            card = null;
            told = null;
            roomNumber++;
            tellAt = beatAt = newsAt = 0f;
            if (lobby != null) Delete(lobby);
            lobby = null;
        }

        static async void Delete(string old)
        {
            try
            {
                await LobbyService.Instance.DeleteLobbyAsync(old);
            }
            catch (Exception)
            {
                // It disappears by itself after half a minute.
            }
        }
    }
}
