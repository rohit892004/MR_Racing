using System;
using Oculus.Platform;
using Oculus.Platform.Models;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Asks the Meta Horizon Store whether the player owns the game, right after the start. Meta wants that from every game in the
    /// store. It needs the app's number, from Meta > Platform > Edit Settings. Without a number it asks nothing, so the game also
    /// runs before it is in the store.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Meta Store Pass")]
    public sealed class MetaStorePass : StorePass
    {
        [Tooltip("On: somebody who doesn't own the game can't play it. The store version always works like that.\nOff: the game only writes the store's answer "
            + "into its log. That is good while you try things out, because the store doesn't know every headset yet.")]
        [SerializeField] bool turnsAway;

#if ROOMRACER_STORE
        void Awake() => turnsAway = true;
#endif

        void Start()
        {
            if (UnityEngine.Application.isEditor || string.IsNullOrEmpty(PlatformSettings.MobileAppID)) return;
            try
            {
                Core.AsyncInitialize().OnComplete(OnStarted);
            }
            catch (Exception e)
            {
                Refuse(e.Message);
            }
        }

        void OnStarted(Message<PlatformInitialize> message)
        {
            if (message.IsError || message.Data.Result != PlatformInitializeResult.Success)
            {
                Refuse(message.IsError ? message.GetError().Message : message.Data.Result.ToString());
                return;
            }
            Entitlements.IsUserEntitledToApplication().OnComplete(OnAnswered);
        }

        void OnAnswered(Message message)
        {
            if (message.IsError)
            {
                Refuse(message.GetError().Message);
                return;
            }
            Debug.LogWarning("The store says: this player owns the game.");
            Answer = StoreAnswer.Yes;
        }

        void Refuse(string why)
        {
            Debug.LogWarning($"The store says: this player doesn't own the game. {(turnsAway ? "" : "It goes on anyway. ")}{why}", this);
            if (turnsAway) Answer = StoreAnswer.No;
        }
    }
}
