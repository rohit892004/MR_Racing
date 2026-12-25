using System;
using Unity.Netcode;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// The front desk of a server. Everybody who connects sees it, asks here for a room, and hears which seat it is or why
    /// not.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class Desk : NetworkBehaviour
    {
        /// <summary>In an answer: this is the room you mean, now show the proof for it.</summary>
        public const byte NoSeat = 255;

        /// <summary>The desk that this device talks to, or null.</summary>
        public static Desk Here { get; private set; }

        /// <summary>On the server: somebody asks for a room.</summary>
        public event Action<ulong, byte[]> Asked;

        /// <summary>On a player's device: the answer. With None the room and the seat are right.</summary>
        public static event Action<Refusal, ulong, int> Answered;

        public override void OnNetworkSpawn() => Here = this;

        public override void OnNetworkDespawn()
        {
            if (Here == this) Here = null;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void EnterRpc(byte[] letter, RpcParams from = default) => Asked?.Invoke(from.Receive.SenderClientId, letter);

        [Rpc(SendTo.SpecifiedInParams)]
        public void AnswerRpc(Refusal refusal, ulong room, byte seat, RpcParams to) => Answered?.Invoke(refusal, room, seat);
    }
}
