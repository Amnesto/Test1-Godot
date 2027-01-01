using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Era.Ui;

// 遭遇战仍分两队。选中某国只切换正在编辑的部队，指挥权由单独的按钮移交。
public static class Alliance
{
    public static void Show(VBoxContainer tools, Shell shell, bool mine, IReadOnlyList<string> members,
        int index, IEnumerable<string> candidates, Func<string, string> label,
        Action<int> select, Action<string> add, Action remove, Action command, bool full)
    {
        foreach (var node in tools.GetChildren()) { tools.RemoveChild(node); node.QueueFree(); }
        var choices = candidates.Except(members).ToArray();
        Button Btn(string text, Action act, string tip)
        {
            var b = Look.Push(text, act, "Seg", tip);
            b.AddThemeFontSizeOverride("font_size", 13);
            return b;
        }
        void Choose()
        {
            var grid = new GridContainer { Columns = 3 };
            foreach (string key in choices)
            {
                var b = grid.Add(Look.Push(label(key), () => { shell.ClosePop(); add(key); }));
                b.CustomMinimumSize = new Vector2(132, 40);
                b.Fill();
            }
            shell.Pop(mine ? "添加盟国 · 我方" : "添加盟国 · 敌方", grid, 500);
        }

        if (members.Count > 1)
        {
            var bar = tools.Add(Look.Flow(3, 3));
            var caption = bar.Add(Look.Text("本队", 13, Look.Ink));
            caption.VerticalAlignment = VerticalAlignment.Center;
            caption.SizeFlagsVertical = Control.SizeFlags.Fill;
            for (int k = 0; k < members.Count; k++)
            {
                int i = k;
                string name = label(members[i]);
                var tab = bar.Add(Btn(mine && i == 0 ? name + " · 你" : name, () => select(i), $"配置{name}的部队"));
                tab.ToggleMode = true;
                tab.ButtonPressed = i == index;
            }
        }
        var row = tools.Add(Look.Flow(4, 3));
        var plus = row.Add(Btn("＋ 盟国", Choose, full ? "两队合计最多 8 国" :
            choices.Length == 0 ? "本年代的国家都已在本队" : "在本队增加一个国家，各国独立配兵"));
        plus.Disabled = full || choices.Length == 0;
        if (members.Count > 1)
        {
            string name = label(members[index]);
            if (mine && index != 0) row.AddChild(Btn("由我指挥", command, $"改为指挥{name}，原部队交给电脑"));
            row.AddChild(Btn("移除", remove, $"将{name}移出本队"));
        }
    }
}
