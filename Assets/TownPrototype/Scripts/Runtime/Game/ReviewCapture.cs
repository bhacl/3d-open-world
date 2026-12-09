using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// F12 in Play Mode saves review pictures to &lt;project&gt;/Captures/Review_&lt;date-time&gt;/:
    ///  1. Street_GameView.png  the Game view exactly as you see it (set the Game view to 1920x1080 first);
    ///  2. one 1920x1080 preview per resident (3D view and top-down), each taken from the same camera angle and the
    ///     same light: the resident steps onto the same spot of the street, idle, facing the camera;
    ///  3. a line-up of all three at normal gameplay distance, in the 3D view and in the top-down view.
    /// The clock stops while it works; everyone goes back to their schedule afterwards.
    /// </summary>
    public class ReviewCapture : MonoBehaviour
    {
        [Tooltip("Where residents stand for their preview (a sunny bit of street in front of Rowan's cottage).")]
        public Vector3 photoSpot = new Vector3(-8.5f, 0f, 0.6f);
        [Tooltip("Direction the residents face for the preview (towards the camera).")]
        public float photoFacingYaw = 200f;
        [Tooltip("Camera distance for the single previews (the default 3D view is 5.5 m behind the player).")]
        public float previewDistance = 4.2f;
        public float previewHeight = 1.9f;
        public int width = 1920;
        public int height = 1080;

        static readonly string[] Order = { "rowan", "mabel", "otto" };
        bool busy;

        void Update()
        {
            if (!busy && InputReader.CapturePressed()) StartCoroutine(CaptureAll());
        }

        IEnumerator CaptureAll()
        {
            busy = true;
            var gm = GameManager.Instance;
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Captures", "Review_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(folder);

            // 1. The actual Game view, UI included.
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, $"Street_GameView_{shot.width}x{shot.height}.png"), shot.EncodeToPNG());
            bool exact = shot.width == width && shot.height == height;
            Destroy(shot);

            var cam = Camera.main;
            var rig = cam != null ? cam.GetComponent<GameCameraRig>() : null;
            if (cam == null || gm == null)
            {
                Debug.LogWarning("[TownPrototype] Review capture: no main camera or GameManager.");
                busy = false;
                yield break;
            }

            gm.pauseForCapture = true;
            var agents = new List<NpcAgent>();
            foreach (var id in Order)
            {
                var a = NpcAgent.Find(id);
                if (a != null) agents.Add(a);
            }
            var saved = new Dictionary<NpcAgent, (Vector3, Quaternion)>();
            foreach (var a in agents) saved[a] = (a.transform.position, a.transform.rotation);
            var player = gm.Player;
            Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
            float playerYaw = player != null ? player.transform.eulerAngles.y : 0f;
            float fov = rig != null ? rig.thirdPersonFieldOfView : cam.fieldOfView;
            float topPitch = rig != null ? rig.pitch : 48f;
            float topDistance = rig != null ? rig.distance : 15f;
            float topFov = rig != null ? rig.fieldOfView : 35f;
            if (rig != null) rig.enabled = false;
            var camPos = cam.transform.position;
            var camRot = cam.transform.rotation;
            float camFov = cam.fieldOfView;

            try
            {
                // Park the player out of shot.
                if (player != null) player.Teleport(photoSpot + new Vector3(0f, 0f, 30f), playerYaw);
                Quaternion facing = Quaternion.Euler(0f, photoFacingYaw, 0f);
                Vector3 toCamera = facing * Vector3.forward;

                // 2. One preview per resident, same spot, same angle, same light.
                foreach (var a in agents)
                {
                    foreach (var other in agents)
                    {
                        other.HoldForPhoto = true;
                        other.transform.position = other == a ? photoSpot : photoSpot + new Vector3(0f, 0f, 40f);
                        other.transform.rotation = facing;
                        other.PhotoLookPoint = photoSpot + toCamera * previewDistance + Vector3.up * previewHeight;
                    }
                    yield return new WaitForSecondsRealtime(0.5f); // let the idle pose settle
                    Vector3 look = photoSpot + Vector3.up * 0.8f;
                    Vector3 eye = photoSpot + Quaternion.Euler(0f, 25f, 0f) * toCamera * previewDistance + Vector3.up * previewHeight;
                    Render(cam, eye, Quaternion.LookRotation(look - eye), fov, Path.Combine(folder, $"Preview_{a.npcId}_3DView.png"));
                    GameCameraRigPose(photoSpot, photoFacingYaw + 180f, topPitch, topDistance, out var tdPos, out var tdRot);
                    Render(cam, tdPos, tdRot, topFov, Path.Combine(folder, $"Preview_{a.npcId}_TopDown.png"));
                }

                // 3. Line-up at gameplay distance: the default 3D view sits about 5.5 m from the player.
                Vector3 side = facing * Vector3.right;
                for (int i = 0; i < agents.Count; i++)
                {
                    var a = agents[i];
                    a.transform.position = photoSpot + side * ((i - 1) * 1.3f);
                    a.transform.rotation = facing;
                    a.PhotoLookPoint = photoSpot + toCamera * 6f + Vector3.up * 2f;
                }
                yield return new WaitForSecondsRealtime(0.5f);
                Vector3 lineupEye = photoSpot + toCamera * 6.2f + Vector3.up * 2.4f;
                Render(cam, lineupEye, Quaternion.LookRotation(photoSpot + Vector3.up * 0.7f - lineupEye), fov, Path.Combine(folder, "Residents_Lineup_3DView.png"));
                GameCameraRigPose(photoSpot, photoFacingYaw + 180f, topPitch, topDistance, out var lPos, out var lRot);
                Render(cam, lPos, lRot, topFov, Path.Combine(folder, "Residents_Lineup_TopDown.png"));
            }
            finally
            {
                foreach (var a in agents)
                {
                    a.HoldForPhoto = false;
                    var (p, r) = saved[a];
                    a.transform.SetPositionAndRotation(p, r);
                }
                if (player != null) player.Teleport(playerPos, playerYaw);
                cam.transform.SetPositionAndRotation(camPos, camRot);
                cam.fieldOfView = camFov;
                if (rig != null) rig.enabled = true;
                gm.pauseForCapture = false;
                gm.SnapWorld();
                busy = false;
            }

            string note = exact ? string.Empty : $" (Game view was {Screen.width}x{Screen.height}; set it to {width}x{height} for the street shot)";
            Debug.Log($"[TownPrototype] Review pictures saved to {folder}{note}");
            gm.ShowToast($"Review pictures saved to Captures/{Path.GetFileName(folder)}{note}");
        }

        static void GameCameraRigPose(Vector3 focus, float yaw, float pitch, float distance, out Vector3 position, out Quaternion rotation)
        {
            GameCameraRig.ComputePose(focus + Vector3.up * 0.9f, yaw, pitch, distance, out position, out rotation);
        }

        void Render(Camera cam, Vector3 position, Quaternion rotation, float fieldOfView, string file)
        {
            cam.transform.SetPositionAndRotation(position, rotation);
            cam.fieldOfView = fieldOfView;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previousTarget = cam.targetTexture;
            var previousActive = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(file, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(tex);
            }
        }
    }
}
