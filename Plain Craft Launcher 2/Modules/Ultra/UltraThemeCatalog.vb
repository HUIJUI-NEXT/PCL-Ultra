''' <summary>浅色界面的强调色目录。每套配色都由原生 HSL 引擎生成完整色阶。</summary>
Public NotInheritable Class UltraThemePreset
    Public ReadOnly Key As String
    Public ReadOnly Name As String
    Public ReadOnly Hue As Integer
    Public ReadOnly Saturation As Integer
    Public Sub New(key As String, name As String, hue As Integer, saturation As Integer)
        Me.Key = key : Me.Name = name : Me.Hue = hue : Me.Saturation = saturation
    End Sub
End Class

Public Module UltraThemeCatalog
    Public ReadOnly Presets As IReadOnlyList(Of UltraThemePreset) = Build().AsReadOnly()
    Private Function Build() As List(Of UltraThemePreset)
        Dim Result As New List(Of UltraThemePreset) From {
            New UltraThemePreset("default", "默认蓝", 210, 85),
            New UltraThemePreset("cool", "冷青", 174, 52),
            New UltraThemePreset("warm", "暖橙", 28, 82),
            New UltraThemePreset("mono", "中性", 210, 10)
        }
        Dim Names = {"绯红", "朱砂", "珊瑚", "赤陶", "杏橙", "琥珀", "蜂蜜", "金叶", "橄榄", "青柠", "嫩叶", "竹青", "苔绿", "森林", "翡翠", "薄荷", "海盐", "青瓷", "碧湾", "湖水", "冰川", "天青", "晴空", "远山", "海蓝", "钴蓝", "深海", "靛青", "鸢尾", "蓝紫", "薰衣草", "紫藤", "丁香", "葡萄", "兰花", "紫罗兰", "莓果", "洋红", "蔷薇", "玫瑰", "樱桃", "胭脂", "烟蓝", "石墨", "雾紫", "鼠尾草", "暖砂", "银松"}
        Dim Hues = {0, 8, 14, 20, 26, 34, 42, 50, 64, 78, 92, 106, 120, 136, 148, 160, 170, 178, 186, 194, 202, 208, 214, 220, 226, 232, 238, 244, 250, 258, 266, 274, 282, 290, 298, 306, 314, 322, 330, 338, 346, 354, 210, 220, 270, 140, 30, 170}
        For i = 0 To Names.Length - 1
            Result.Add(New UltraThemePreset("palette-" & (i + 1).ToString("00"), Names(i), Hues(i), If(i >= 42, 22, 62)))
        Next
        '保留前52套的键和值；新增36色相×3档饱和度，共160套全局强调配色。
        Dim Families = {"红", "朱", "橘", "杏", "金", "黄", "柠", "芽", "叶", "竹", "苔", "林", "翠", "玉", "薄荷", "松", "青", "湖", "碧", "冰", "天", "海", "蓝", "钴", "靛", "鸢", "藤", "紫", "兰", "葡", "莓", "品红", "蔷", "玫", "樱", "胭"}
        Dim Levels = {32, 48, 76}
        Dim LevelNames = {"雾", "柔", "澄"}
        For family = 0 To Families.Length - 1
            For level = 0 To Levels.Length - 1
                Result.Add(New UltraThemePreset("spectrum-" & family.ToString("00") & "-" & level, LevelNames(level) & Families(family), family * 10, Levels(level)))
            Next
        Next
        Return Result
    End Function
    Public Function Find(Key As String) As UltraThemePreset
        Return Presets.FirstOrDefault(Function(p) String.Equals(p.Key, Key, StringComparison.OrdinalIgnoreCase))
    End Function
End Module
