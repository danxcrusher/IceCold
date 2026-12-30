using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using UnityEngine.Networking;
#endif

namespace SnowRoyale
{
    /// <summary>
    /// Finds out which place in the world with a game server is closest. Unity's own test does not work in web browsers
    /// and costs 10 seconds. So this knocks on the public "are you there" pages of a big internet company that has
    /// computers in the same places, and takes the place that answers quickest. Nothing about the player is sent.
    /// </summary>
    public static class ServerFinder
    {
        // Unity's name for the place, and that of a neighbour that answers.
        static readonly (string server, string neighbour)[] Places =
        {
            ("europe-north1", "eu-north-1"), ("europe-west4", "eu-central-1"), ("us-east1", "us-east-1"),
            ("us-central1", "us-east-2"), ("us-west1", "us-west-2"), ("southamerica-east1", "sa-east-1"),
            ("asia-south1", "ap-south-1"), ("asia-southeast1", "ap-southeast-1"), ("asia-northeast1", "ap-northeast-1"),
            ("australia-southeast1", "ap-southeast-2")
        };

        const int Knocks = 4;
        const float GiveUp = 7f;
        /// <summary>With fewer answers than this the internet is too bad to compare anything.</summary>
        const int Enough = 3;
        /// <summary>
        /// On bad internet the times jump around, and by luck a place at the other end of the world can look a little
        /// quicker. So another place only wins when it needs less than this part of the usual place's time.
        /// </summary>
        const float ClearlyBetter = 0.7f;

        static bool started;

        /// <summary>The closest place, or null while we do not know it.</summary>
        public static string Best { get; private set; }

        /// <summary>For tests: every place with its milliseconds.</summary>
        public static string Report { get; private set; } = string.Empty;

        /// <summary>Starts looking in the background. Only the first call does something.</summary>
        /// <param name="usual">The place to stay with unless another one is clearly closer.</param>
        public static async void Begin(string usual)
        {
            if (started) return;
            started = true;
            try
            {
                var urls = new string[Places.Length];
                for (int i = 0; i < urls.Length; i++) urls[i] = $"https://dynamodb.{Places[i].neighbour}.amazonaws.com/ping";
                Choose(await Knock(urls), usual);
            }
            catch (Exception e) { Debug.LogWarning($"Looking for the closest server failed: {e.Message}"); }
        }

        public static void Choose(IReadOnlyList<float> times, string usual)
        {
            int best = -1, answers = 0, home = Array.FindIndex(Places, p => p.server == usual);
            Report = string.Empty;
            for (int i = 0; i < Places.Length; i++)
            {
                if (times[i] <= 0f) continue;
                answers++;
                Report += $"{Places[i].server} {times[i]:0}  ";
                if (best < 0 || times[i] < times[best]) best = i;
            }
            if (answers < Enough || home < 0 || times[home] <= 0f) return;
            Best = times[best] < times[home] * ClearlyBetter ? Places[best].server : usual;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void KnockStart(string urls, int knocks);
        [DllImport("__Internal")] static extern string KnockResult();

        static async Task<float[]> Knock(string[] urls)
        {
            KnockStart(string.Join(" ", urls), Knocks);
            await Awaitable.WaitForSecondsAsync(GiveUp);
            string[] parts = KnockResult().Split(' ');
            var times = new float[urls.Length];
            for (int i = 0; i < times.Length && i < parts.Length; i++)
                float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out times[i]);
            return times;
        }
#else
        static async Task<float[]> Knock(string[] urls)
        {
            var times = new float[urls.Length];
            var all = new Task[urls.Length];
            for (int i = 0; i < all.Length; i++) all[i] = KnockOne(urls[i], i, times);
            await Task.WhenAll(all);
            return times;
        }

        static async Task KnockOne(string url, int index, float[] times)
        {
            float end = Time.realtimeSinceStartup + GiveUp;
            for (int i = 0; i < Knocks && Time.realtimeSinceStartup < end; i++)
            {
                using UnityWebRequest request = UnityWebRequest.Get(url);
                request.timeout = 3;
                float from = Time.realtimeSinceStartup;
                await request.SendWebRequest();
                // The first knock also has to find the way and agree on a secret code, so it does not count.
                if (i == 0 || request.result != UnityWebRequest.Result.Success) continue;
                float took = (Time.realtimeSinceStartup - from) * 1000f;
                if (times[index] <= 0f || took < times[index]) times[index] = took;
            }
        }
#endif
    }
}
