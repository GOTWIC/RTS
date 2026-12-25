using System;
using UnityEditor;
using UnityEngine;

namespace Rts.Client.Editor
{
    /// <summary>Everything that has to be regenerated after art, shaders or sounds changed, in one Unity start.</summary>
    public static class BuildAll
    {
        [MenuItem("RTS/Build Everything")]
        public static void Run()
        {
            try
            {
                GameAssetsBuilder.Run();
                ModelSetBuilder.Build();
                Showcase.Render();
                if (Application.isBatchMode) { EditorApplication.Exit(0); }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.Log("CI: FAIL " + e.Message);
                if (Application.isBatchMode) { EditorApplication.Exit(1); }
            }
        }
    }
}
