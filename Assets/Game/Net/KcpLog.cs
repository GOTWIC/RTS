namespace Rts.Net
{
    /// <summary>The UDP library reports every connection step and every odd packet, which strangers could use to
    /// flood the log. Problems of real connections arrive through its error callback.</summary>
    internal static class KcpLog
    {
        public static void Quiet() => kcp2k.Log.Info = kcp2k.Log.Warning = _ => { };
    }
}
