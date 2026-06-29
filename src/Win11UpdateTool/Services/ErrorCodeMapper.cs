using Win11UpdateTool.Localization;

namespace Win11UpdateTool.Services;

public static class ErrorCodeMapper
{
    private static readonly Dictionary<uint, (string MsgKey, string SugKey)> Map = new()
    {
        [0x80240016] = ("Err_80240016_Msg", "Err_80240016_Sug"),
        [0x80240017] = ("Err_80240017_Msg", "Err_80240017_Sug"),
        [0x80240022] = ("Err_80240022_Msg", "Err_80240022_Sug"),
        [0x8024402F] = ("Err_8024402F_Msg", "Err_8024402F_Sug"),
        [0x80070005] = ("Err_80070005_Msg", "Err_80070005_Sug"),
        [0x80240438] = ("Err_80240438_Msg", "Err_80240438_Sug"),
        [0x8024001E] = ("Err_8024001E_Msg", "Err_8024001E_Sug"),
        [0x8024200D] = ("Err_8024200D_Msg", "Err_8024200D_Sug"),
    };

    public static string Describe(int hResult)
    {
        var code = unchecked((uint)hResult);
        if (Map.TryGetValue(code, out var entry))
        {
            return L.Format("Fmt_Err_Describe",
                L.Get(entry.MsgKey),
                L.Get(entry.SugKey),
                code);
        }

        return L.Format("Fmt_Err_Generic", code, hResult);
    }

    public static string DescribeForResultCode(int resultCode) => resultCode switch
    {
        2 => L.Get("ResultCode_2"),
        3 => L.Get("ResultCode_3"),
        4 => L.Get("ResultCode_4"),
        5 => L.Get("ResultCode_5"),
        _ => Describe(resultCode)
    };
}
