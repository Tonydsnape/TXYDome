// 只进显式构建的验收 Player。普通游戏构建不读取命令行文件，也不会自动退出。
#if FX_PLAYER_CHECK && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace TXYDome.FixedLockstep
{
    public sealed partial class FixedLockstepLab
    {
        private IEnumerator Start()
        {
            paused = true;
            yield return null;
            yield return new WaitForEndOfFrame();
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                int opt = Array.IndexOf(args, "-fxReference");
                if (opt < 0 || opt + 1 >= args.Length) throw new ArgumentException("Supply -fxReference <server.fxr>.");
                byte[] reference = File.ReadAllBytes(args[opt + 1]);
                ResetReplay();
                paused = true;
                if (reference.Length != FlightState.HeaderSize + FlightState.ByteSize * tape.Length) throw new InvalidDataException("Invalid trace length.");
                byte[] stateBytes = new byte[FlightState.ByteSize];
                FlightState.WriteHeader(stateBytes);
                for (int j = 0; j < FlightState.HeaderSize; j++)
                    if (stateBytes[j] != reference[j]) throw new InvalidDataException($"Player mismatch: header byte {j}.");
                for (int i = 0; i < tape.Length; i++)
                {
                    Advance();
                    server.Write(stateBytes);
                    for (int j = 0; j < stateBytes.Length; j++)
                        if (stateBytes[j] != reference[FlightState.HeaderSize + i * stateBytes.Length + j])
                            throw new InvalidDataException($"Player mismatch: tick {i + 1}, state byte {j}.");
                }
                if (firstDifference != 0) throw new InvalidDataException("Unexpected local desync.");
                ResetReplay();
                for (int i = 0; i < 24; i++) { flipNext = i == 23; Advance(); }
                if (firstDifference != 24) throw new InvalidDataException("Fault injection not detected at tick 24.");
                ResetReplay();
                paused = true;
                for (int i = 0; i < 420; i++) Advance();
                if (firstDifference != 0 || server.Frame != 420) throw new InvalidDataException("Replay reset failed.");
                Debug.Log("[FXR1 PLAYER] PASS 600/600 wire states, fault at 24, reset and replay.");
            }
            catch (Exception e) { Debug.LogException(e); Application.Quit(1); yield break; }

            yield return new WaitForEndOfFrame();
            string[] options = Environment.GetCommandLineArgs();
            int shot = Array.IndexOf(options, "-fxScreenshot");
            if (shot >= 0)
            {
                try
                {
                    var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(options[shot + 1], image.EncodeToPNG());
                    Destroy(image);
                }
                catch (Exception e) { Debug.LogException(e); Application.Quit(1); yield break; }
            }
            Application.Quit(0);
        }
    }
}
#endif
