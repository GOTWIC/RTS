using System;
using UnityEngine;

namespace Rts.Client.Ui
{
    /// <summary>Runs something each frame after the camera has moved.</summary>
    [DefaultExecutionOrder(200)]
    internal sealed class AfterCamera : MonoBehaviour
    {
        public Action Act;
        private void LateUpdate() => Act?.Invoke();
    }
}
