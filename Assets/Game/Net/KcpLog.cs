namespace Rts.Net
{
    /// <summary>The UDP library reports every connection step by default. Only problems matter here.</summary>
    internal static class KcpLog
    {
        public static void Quiet() => kcp2k.Log.Info = _ => { };
    }
}
