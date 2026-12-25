using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// One room on the wire. Only its players see it. They ask for things here, and the server tells them what is true.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class RoomLink : NetworkBehaviour
    {
        /// <summary>The rooms this device is in. A player's device has one at most.</summary>
        public static readonly List<RoomLink> Here = new List<RoomLink>();

        /// <summary>The server answers what the players ask. It is null on their devices.</summary>
        public IRoomDesk Server { get; set; }

        /// <summary>On a player's device.</summary>
        public event Action<CarsPacket> CarsCame;
        public event Action<double, double> TimeCame;
        public event Action<int, int> SparkCaught;
        public event Action<int> SparkRefused;
        public event Action<float> CarCorrected;
        public event Action<byte[]> Saved;

        public readonly SheetVariable sheet = new SheetVariable();

        public override void OnNetworkSpawn() => Here.Add(this);
        public override void OnNetworkDespawn() => Here.Remove(this);

        // ---- from a player to the server

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        public void CarRpc(CarPacket car, RpcParams from = default) => Server?.OnCar(this, from.Receive.SenderClientId, car.car);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        public void TimeRpc(double sentAt, float trip, RpcParams from = default) => Server?.OnTime(this, from.Receive.SenderClientId, sentAt, trip);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReadyRpc(bool isReady, RpcParams from = default) => Server?.OnReady(this, from.Receive.SenderClientId, isReady);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void PlanRpc(byte[] plan, RpcParams from = default) => Server?.OnPlan(this, from.Receive.SenderClientId, plan);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void StartNowRpc(RpcParams from = default) => Server?.OnStartNow(this, from.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void OnStartLineRpc(bool isSet, RpcParams from = default) => Server?.OnStartLine(this, from.Receive.SenderClientId, isSet);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void CatchRpc(ushort spark, RpcParams from = default) => Server?.OnCatch(this, from.Receive.SenderClientId, spark);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void PadRpc(byte pad, RpcParams from = default) => Server?.OnPad(this, from.Receive.SenderClientId, pad);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void LeaveRpc(RpcParams from = default) => Server?.OnLeave(this, from.Receive.SenderClientId);

        // ---- from the server to the players

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        public void CarsRpc(CarsPacket cars, RpcParams to) => CarsCame?.Invoke(cars);

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        public void TimeAnswerRpc(double sentAt, double roomTime, RpcParams to) => TimeCame?.Invoke(sentAt, roomTime);

        [Rpc(SendTo.SpecifiedInParams)]
        public void SparkRpc(ushort spark, byte seat, RpcParams to) => SparkCaught?.Invoke(spark, seat);

        [Rpc(SendTo.SpecifiedInParams)]
        public void NoSparkRpc(ushort spark, RpcParams to) => SparkRefused?.Invoke(spark);

        [Rpc(SendTo.SpecifiedInParams)]
        public void CorrectRpc(float way, RpcParams to) => CarCorrected?.Invoke(way);

        [Rpc(SendTo.SpecifiedInParams)]
        public void SavedRpc(byte[] saved, RpcParams to) => Saved?.Invoke(saved);
    }

    /// <summary>The server's side of a Room Link.</summary>
    public interface IRoomDesk
    {
        void OnCar(RoomLink room, ulong device, PackedCar car);
        void OnTime(RoomLink room, ulong device, double sentAt, float trip);
        void OnReady(RoomLink room, ulong device, bool isReady);
        void OnPlan(RoomLink room, ulong device, byte[] plan);
        void OnStartNow(RoomLink room, ulong device);
        void OnStartLine(RoomLink room, ulong device, bool isSet);
        void OnCatch(RoomLink room, ulong device, int spark);
        void OnPad(RoomLink room, ulong device, byte pad);
        void OnLeave(RoomLink room, ulong device);
    }
}
