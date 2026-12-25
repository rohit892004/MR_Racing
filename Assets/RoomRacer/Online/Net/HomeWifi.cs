#if UNITY_ANDROID && !UNITY_EDITOR
using System;
#endif
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>What only Android itself knows or does about the Wi-Fi.</summary>
    static class HomeWifi
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject listening;

        /// <summary>
        /// To save power, Android doesn't listen to calls that go to everybody on the Wi-Fi. A headset that is a server has to
        /// hear them, or the others don't find it at once.
        /// </summary>
        public static void Listen(bool on)
        {
            try
            {
                if (on == (listening != null)) return;
                if (!on)
                {
                    listening.Call("release");
                    listening.Dispose();
                    listening = null;
                    return;
                }
                using AndroidJavaObject wifi = Service("wifi");
                listening = wifi.Call<AndroidJavaObject>("createMulticastLock", "RoomRacer");
                listening.Call("setReferenceCounted", false);
                listening.Call("acquire");
            }
            catch (Exception error)
            {
                // Then the others ask every address one by one. That takes a few seconds longer.
                Debug.LogWarning($"The headset doesn't hear calls on the Wi-Fi: {error.Message}");
                listening = null;
            }
        }

        /// <summary>How many bits of the headset's address say which network it is in. 0 if that is not known.</summary>
        public static int PrefixLength()
        {
            try
            {
                using AndroidJavaObject connections = Service("connectivity");
                using AndroidJavaObject network = connections.Call<AndroidJavaObject>("getActiveNetwork");
                if (network == null) return 0;
                using AndroidJavaObject link = connections.Call<AndroidJavaObject>("getLinkProperties", network);
                using AndroidJavaObject addresses = link.Call<AndroidJavaObject>("getLinkAddresses");
                for (int i = 0; i < addresses.Call<int>("size"); i++)
                {
                    using AndroidJavaObject one = addresses.Call<AndroidJavaObject>("get", i);
                    using AndroidJavaObject address = one.Call<AndroidJavaObject>("getAddress");
                    if (address.Call<string>("getHostAddress").IndexOf(':') < 0) return one.Call<int>("getPrefixLength");
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"The size of the network is not known: {error.Message}");
            }
            return 0;
        }

        static AndroidJavaObject Service(string name)
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using AndroidJavaObject app = activity.Call<AndroidJavaObject>("getApplicationContext");
            return app.Call<AndroidJavaObject>("getSystemService", name);
        }
#else
        public static void Listen(bool on)
        {
        }

        public static int PrefixLength() => 0;
#endif
    }
}
