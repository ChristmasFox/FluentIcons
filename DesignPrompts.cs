using System.IO;
using System.Text;

static class DesignPrompts {
    static string Read(string name) {
        using (var stream = typeof(DesignPrompts).Assembly.GetManifestResourceStream("Design." + name))
        using (var reader = new StreamReader(stream, Encoding.UTF8))
            return reader.ReadToEnd().Trim();
    }

    public static string Software(string subject) {
        return Software(subject, false);
    }

    public static string Software(string subject, bool gemini) {
        var text = "为" + subject + "重新设计图标。\n" + Read("Common") + "\n" + Read("Software");
        return gemini ? text + "\n" + Read("Gemini") : text;
    }

    public static string Game(string mode) {
        string crop;
        switch (mode) {
            case "free": crop = "保持透明背景和独立轮廓。"; break;
            case "original": crop = "保留已有边框。"; break;
            case "c": crop = "画面铺满正方形，保留圆心和圆形主体，交由本地引擎裁圆。"; break;
            case "s": crop = "画面铺满正方形，保留四角内容，由本地引擎处理圆角。"; break;
            default: crop = "保留原有透明区域和边框。"; break;
        }
        return Read("Common") + "\n" + Read("Game") + "\n" + crop;
    }
}
