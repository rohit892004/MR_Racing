// Temporary. Written by Claude to film the game for the trailer. Goes away with the Setup Check folder.
#if UNITY_EDITOR
using System;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Films what a camera sees into a video file. Every frame is the sum of many pictures, taken a moment and a few millimetres
    /// apart, the way a real camera sees fast cars and a soft background.
    /// </summary>
    public sealed class FilmTape : IDisposable
    {
        public const int Rate = 30;

        readonly RenderTexture seen;
        readonly RenderTexture sum;
        readonly RenderTexture done;
        readonly Material adds;
        readonly Texture2D page;
        MediaEncoder encoder;
        int pictures;

        public FilmTape(int width, int height)
        {
            seen = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            sum = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            done = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            adds = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/RoomRacerSetupCheck/Film/FilmSum.shader"));
            page = new Texture2D(width, height, TextureFormat.RGBA32, false);
            seen.Create();
            sum.Create();
            done.Create();
        }

        public int Frames { get; private set; }
        public float Shape => (float)seen.width / seen.height;

        public void Open(string file, int bitsPerSecond)
        {
            Close();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            if (File.Exists(file)) File.Delete(file);
            var video = new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = Rate, numConsecutiveBFrames = 0, profile = VideoEncodingProfile.H264High })
            {
                frameRate = new MediaRational(Rate), width = (uint)seen.width, height = (uint)seen.height, targetBitRate = (uint)bitsPerSecond, includeAlpha = false,
            };
            encoder = new MediaEncoder(file, video);
            Frames = 0;
            Clear();
        }

        void Clear()
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = sum;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
            pictures = 0;
        }

        /// <summary>
        /// Several pictures of this moment. Lens is how wide the opening of the camera is, and sharp how far away things are
        /// sharp (metres). Number counts on through the whole frame, so all its pictures are different. The camera moves from one
        /// pose to the other meanwhile, or a quick turn would show everything several times instead of blurred.
        /// </summary>
        public void Expose(Camera eye, Pose from, Pose to, int count, float lens, float sharp, int all)
        {
            eye.ResetProjectionMatrix();
            eye.aspect = Shape;
            Matrix4x4 plain = eye.projectionMatrix;
            eye.targetTexture = seen;
            for (int i = 0; i < count; i++)
            {
                int number = pictures;
                float far = Mathf.Sqrt((number + 0.5f) / Mathf.Max(all, 1)) * lens;
                float turn = number * 2.3999632f;
                float x = Mathf.Cos(turn) * far, y = Mathf.Sin(turn) * far;
                Matrix4x4 bent = plain;
                bent.m02 += -plain.m00 * x / Mathf.Max(sharp, 0.05f) + (Part(number + 1, 2) - 0.5f) * 2f / seen.width;
                bent.m12 += -plain.m11 * y / Mathf.Max(sharp, 0.05f) + (Part(number + 1, 3) - 0.5f) * 2f / seen.height;
                float part = (i + 0.5f) / count;
                Quaternion turned = Quaternion.Slerp(from.rotation, to.rotation, part);
                eye.transform.SetPositionAndRotation(Vector3.Lerp(from.position, to.position, part) + turned * new Vector3(x, y, 0f), turned);
                eye.projectionMatrix = bent;
                eye.Render();
                adds.SetFloat("_Weight", 1f);
                Graphics.Blit(seen, sum, adds, 0);
                pictures++;
            }
            eye.ResetProjectionMatrix();
        }

        // Evenly spread numbers from 0 to 1.
        static float Part(int number, int foot)
        {
            float part = 0f;
            for (float step = 1f / foot; number > 0; number /= foot, step /= foot) part += number % foot * step;
            return part;
        }

        /// <summary>The frame is complete. With a name, it is also saved as a picture.</summary>
        public void Next(string still = null)
        {
            if (pictures == 0) return;
            adds.SetFloat("_Weight", 1f / pictures);
            Graphics.Blit(sum, done, adds, 1);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = done;
            page.ReadPixels(new Rect(0, 0, done.width, done.height), 0, 0, false);
            page.Apply(false);
            RenderTexture.active = before;
            encoder?.AddFrame(page);
            Frames++;
            if (still != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(still));
                File.WriteAllBytes(still, page.EncodeToPNG());
            }
            Clear();
        }

        public void Close()
        {
            encoder?.Dispose();
            encoder = null;
        }

        public void Dispose()
        {
            Close();
            seen.Release();
            sum.Release();
            done.Release();
            UnityEngine.Object.Destroy(page);
            UnityEngine.Object.Destroy(adds);
        }
    }
}
#endif
