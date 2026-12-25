using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The size and place of everything in the test room: two stacks of cartons, a board across them, two ramps
    /// and a table. The Room Racer menu builds the scene from this list.
    /// </summary>
    public static class TestRoomPlan
    {
        public enum Kind { Floor, Carton, Board, Table }

        public readonly struct Piece
        {
            public readonly string name;
            public readonly Kind kind;
            public readonly Vector3 centre;
            public readonly Vector3 size;

            /// <summary>Degrees around the x axis. Negative climbs towards +z.</summary>
            public readonly float tilt;

            public Piece(string name, Kind kind, Vector3 centre, Vector3 size, float tilt = 0f)
            {
                this.name = name;
                this.kind = kind;
                this.centre = centre;
                this.size = size;
                this.tilt = tilt;
            }
        }

        const float CartonHeight = 0.275f;
        const float BoardWidth = 0.6f;
        const float BoardThickness = 0.015f;
        const float Deck = 2f * CartonHeight + BoardThickness;
        const float TableHeight = 0.74f;

        public static IReadOnlyList<Piece> Pieces { get; } = BuildPieces();

        /// <summary>A finished loop: up the ramp, over the bridge, behind the table, back through the tunnel.</summary>
        public static List<Vector3> ExampleTrack(float lift)
        {
            var points = new List<Vector3>
            {
                new Vector3(0f, 0f, -1.7f),
                new Vector3(0f, 0f, -0.8f),
                new Vector3(0f, 0f, -0.02f),
                new Vector3(0f, Deck, 0.76f),
                new Vector3(0f, Deck, 1.6f),
                new Vector3(0f, Deck, 2.43f),
                new Vector3(0f, 0f, 3.21f),
                new Vector3(-0.35f, 0f, 4f),
                new Vector3(-1.3f, 0f, 4.4f),
                new Vector3(-2.2f, 0f, 3.8f),
                new Vector3(-2.2f, 0f, 2.6f),
                new Vector3(-1.3f, 0f, 1.75f),
                new Vector3(0f, 0f, 1.595f),
                new Vector3(1.2f, 0f, 1.45f),
                new Vector3(2.1f, 0f, 0.7f),
                new Vector3(1.7f, 0f, -0.4f),
                new Vector3(2.1f, 0f, -1.5f),
                new Vector3(1.4f, 0f, -2.6f),
                new Vector3(0.35f, 0f, -2.6f),
            };
            for (int i = 0; i < points.Count; i++) points[i] += Vector3.up * lift;
            return points;
        }

        static List<Piece> BuildPieces()
        {
            var pieces = new List<Piece>
            {
                new Piece("Floor", Kind.Floor, new Vector3(0f, -0.05f, 0.9f), new Vector3(8f, 0.1f, 9f)),
                BoardBetween("Ramp Up", new Vector3(0f, 0f, 0f), new Vector3(0f, Deck, 0.74f)),
                BoardBetween("Bridge", new Vector3(0f, Deck, 1.05f), new Vector3(0f, Deck, 2.14f)),
                BoardBetween("Ramp Down", new Vector3(0f, Deck, 2.45f), new Vector3(0f, 0f, 3.19f)),
            };
            AddCartons(pieces, 0.97f);
            AddCartons(pieces, 2.22f);
            AddTable(pieces, new Vector3(-1.35f, 0f, 3f), new Vector2(0.8f, 1.3f));
            return pieces;
        }

        // A thin board whose top face runs from one spot to the other.
        static Piece BoardBetween(string name, Vector3 from, Vector3 to)
        {
            Vector3 run = to - from;
            float tilt = -Mathf.Atan2(run.y, run.z) * Mathf.Rad2Deg;
            Vector3 up = Vector3.Cross(run.normalized, Vector3.right);
            Vector3 centre = (from + to) * 0.5f - up * (BoardThickness * 0.5f);
            return new Piece(name, Kind.Board, centre, new Vector3(BoardWidth, BoardThickness, run.magnitude), tilt);
        }

        static void AddCartons(List<Piece> pieces, float z)
        {
            for (int i = 0; i < 2; i++)
            {
                var centre = new Vector3(0f, CartonHeight * (i + 0.5f), z);
                pieces.Add(new Piece("Carton", Kind.Carton, centre, new Vector3(0.62f, CartonHeight, 0.5f)));
            }
        }

        static void AddTable(List<Piece> pieces, Vector3 spot, Vector2 top)
        {
            const float Thickness = 0.04f;
            const float Leg = 0.05f;
            pieces.Add(new Piece("Table Top", Kind.Table, spot + Vector3.up * (TableHeight - Thickness * 0.5f),
                new Vector3(top.x, Thickness, top.y)));

            float legHeight = TableHeight - Thickness;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    var offset = new Vector3(x * (top.x - Leg) * 0.5f, legHeight * 0.5f, z * (top.y - Leg) * 0.5f);
                    pieces.Add(new Piece("Table Leg", Kind.Table, spot + offset, new Vector3(Leg, legHeight, Leg)));
                }
            }
        }
    }
}
