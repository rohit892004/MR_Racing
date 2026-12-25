using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// The server's window on a computer at home: the rooms, their codes, who is there, and a QR code to walk up to with the
    /// headset.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class ServerWindow : MonoBehaviour
    {
        static readonly Color Night = new Color(0.07f, 0.08f, 0.13f);
        static readonly Color Light = new Color(0.93f, 0.95f, 1f);
        static readonly Color Warm = new Color(1f, 0.72f, 0.3f);

        ServerMain main;
        Texture2D picture;
        string pictureText;
        string address;
        GUIStyle title, big, text;

        public void Show(ServerMain of)
        {
            main = of;
            address = OwnAddress();
        }

        static string OwnAddress()
        {
            foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
            {
                // The one with a way out is the Wi-Fi or the cable, and not something virtual.
                if (card.OperationalStatus != OperationalStatus.Up || card.GetIPProperties().GatewayAddresses.Count == 0) continue;
                foreach (UnicastIPAddressInformation one in card.GetIPProperties().UnicastAddresses)
                    if (one.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(one.Address)) return one.Address.ToString();
            }
            return "?";
        }

        void OnGUI()
        {
            float scale = Mathf.Max(0.5f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            MakeStyles();
            GUI.color = Night;
            GUI.DrawTexture(new Rect(0f, 0f, width, 720f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(40f, 28f, width - 80f, 50f), "Room Racer server", title);

            RoomServer server = main.Server;
            Room shown = null;
            float y = 100f;
            foreach (Room room in server.House.Rooms)
            {
                if (shown == null || room.Sheet.phase == RoomPhase.Lobby && shown.Sheet.phase != RoomPhase.Lobby) shown = room;
                if (y > 620f) continue;
                GUI.Label(new Rect(40f, y, 220f, 44f), RoomSheet.Spell(room.Sheet.code), big);
                GUI.Label(new Rect(250f, y + 6f, width - 640f, 90f), Describe(room), text);
                y += 74f;
            }
            if (shown == null)
            {
                GUI.Label(new Rect(40f, 110f, width - 420f, 200f), "No room is open yet.\n\nPut on a headset on this Wi-Fi, start Room Racer, choose Play Together and make a room. It finds this computer by itself.", text);
                return;
            }
            Draw(RoomTicket.Write(address, server.Plan.port, shown.Sheet.code), new Rect(width - 340f, 110f, 300f, 300f));
            GUI.Label(new Rect(width - 340f, 424f, 300f, 90f), $"Look at this with a headset to join {RoomSheet.Spell(shown.Sheet.code)}.", text);
        }

        static string Describe(Room room)
        {
            var names = new List<string>();
            foreach (SeatSheet seat in room.Sheet.seats) names.Add(seat.isConnected ? seat.Label : seat.Label + " (lost)");
            return $"{room.Sheet.phase}, {room.Sheet.plan.metres} metres\n{string.Join(", ", names)}";
        }

        void Draw(string ticket, Rect area)
        {
            if (ticket != pictureText)
            {
                pictureText = ticket;
                bool[,] dots = QrCode.Make(ticket);
                int size = dots.GetLength(0) + 8;
                if (picture != null) Destroy(picture);
                picture = new Texture2D(size, size, TextureFormat.RGB24, false) { filterMode = FilterMode.Point };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        bool isDark = x > 3 && y > 3 && x < size - 4 && y < size - 4 && dots[x - 4, y - 4];
                        picture.SetPixel(x, size - 1 - y, isDark ? Color.black : Color.white);
                    }
                picture.Apply();
            }
            GUI.DrawTexture(area, picture);
        }

        void MakeStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
            title.normal.textColor = Light;
            big = new GUIStyle(title) { fontSize = 38 };
            big.normal.textColor = Warm;
            text = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
            text.normal.textColor = Light;
        }
    }
}
