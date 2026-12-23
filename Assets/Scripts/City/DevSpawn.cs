using System;
using UnityEngine;

namespace Frefe.City
{
    // Launch option for testing builds: `frefe.exe -spawn x,z[,yaw]` starts the player at that spot.
    static class DevSpawn
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-spawn");
            if (i < 0 || i + 1 >= args.Length) return;
            var parts = args[i + 1].Split(',');
            if (parts.Length < 2 || !float.TryParse(parts[0], out var x) || !float.TryParse(parts[1], out var z)) return;
            float yaw = parts.Length > 2 && float.TryParse(parts[2], out var yawArg) ? yawArg : 0f;

            var player = GameObject.FindGameObjectWithTag("Player");
            if (!player) return;
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            Physics.SyncTransforms();   // the terrain collider was created this frame
            float ground = Physics.Raycast(new Vector3(x, 2000f, z), Vector3.down, out var hit, 4000f, ~(1 << 30), QueryTriggerInteraction.Ignore) ? hit.point.y + 0.3f : 0.3f;
            player.transform.SetPositionAndRotation(new Vector3(x, ground, z), Quaternion.Euler(0, yaw, 0));
            if (cc) cc.enabled = true;
            // The camera target is a child, so the follow camera snaps along with it.
            var root = player.transform.Find("PlayerCameraRoot");
            if (root) root.rotation = Quaternion.Euler(0, yaw, 0);
        }
    }
}
