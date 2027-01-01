using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;
using Rule = Era.Sim.Rule;
using Sky = Era.Sim.Sky;

namespace Era.Ui;

public partial class SetupPage
{
    // 第 0 队是玩家一侧，每队首位为主国。编辑哪个国家与实际指挥哪个国家分开。
    readonly List<SideCfg>[] _teams = [[], []];
    readonly int[] _edit = [0, 0];
    SideCfg Current(int team) => _teams[team][_edit[team]];
    int Count => _teams[0].Count + _teams[1].Count;
    bool Matches(Skirmish.Fame f, int i) => f.Matches(i, _teams[i].Select(s => s.Nat));
    Kind[] Roster(SideCfg s) => Skirmish.Kinds(s.Nat, C0.Era).ToArray();

    Dictionary<string, int> FillOf(int i, SideCfg s, string pre) =>
        Skirmish.OpenArmy(s.Nat, C0.Era, Budget(i), pre, ++_seed);

    SideCfg NewMember(int i, string nat)
    {
        var s = new SideCfg { Nat = nat, Era = C0.Era };
        s.Army = FillOf(i, s, "bal");
        return s;
    }

    void ResetTeams()
    {
        for (int i = 0; i < 2; i++)
        {
            _teams[i] = [NewMember(i, C0.Nat[i])];
            _edit[i] = 0;
        }
    }

    void RestoreTeams()
    {
        var f = Now;
        if (C0.Allies is not { Length: 2 }) C0.ClearAllies();
        for (int i = 0; i < 2; i++)
            _teams[i].Add(new SideCfg { Nat = C0.Nat[i], Era = C0.Era, Army = C0.Army[i] });
        for (int i = 0; i < 2; i++)
        {
            var team = _teams[i];
            foreach (var s in C0.Allies[i] ?? [])
            {
                if (Count >= 8) break;
                if (s?.Nat != null && s.Era == C0.Era && Db.Nat.TryGetValue(s.Nat, out var n)
                    && n.Eras.Contains(C0.Era)) team.Add(s);
            }
            // 旧版两场希腊联军将外援存在主国兵单里。读档时把这些编队交还给对应的盟国。
            if (f != null && C0.Nat.SequenceEqual(f.Nat) && team[0].Army is { Count: > 0 } army)
            {
                foreach (string nat in f.Allies[i])
                {
                    if (Count >= 8 || team.Any(s => s.Nat == nat)) continue;
                    var foreign = army.Where(p => p.Value > 0 && Db.Nat[nat].Kinds.Contains(p.Key)
                        && !Db.Nat[team[0].Nat].Kinds.Contains(p.Key)).ToDictionary();
                    if (foreign.Count > 0)
                        team.Add(new SideCfg { Nat = nat, Era = C0.Era, Army = foreign });
                }
            }
            foreach (var s in team)
            {
                if (s.Army is { Count: 0 }) continue;
                if (s.Army != null)
                {
                    var valid = Roster(s).Select(k => k.Id).ToHashSet();
                    foreach (var k in s.Army.Keys.ToArray())
                        if (s.Army[k] <= 0 || !valid.Contains(k)) s.Army.Remove(k);
                }
                if (s.Army == null || s.Army.Count == 0) s.Army = FillOf(i, s, "bal");
            }
        }
    }

    void Save()
    {
        for (int i = 0; i < 2; i++)
        {
            var team = _teams[i];
            C0.Nat[i] = team[0].Nat;
            C0.Army[i] = team[0].Army;
            C0.Allies[i] = team.Skip(1).ToList();
        }
        Prefs.SaveLast("skirmish", C0);
    }

    void Nation(int i, string nat)
    {
        if (Current(i).Nat == nat) return;
        _teams[i][_edit[i]] = NewMember(i, nat);
        Sync();
    }

    void ShowTeam(int i)
    {
        var team = _teams[i];
        var p = _p[i];
        var s = Current(i);
        bool mine = i == 0;
        foreach (var member in team) member.Funds = Budget(i);
        p.Who = mine ? _edit[i] == 0 ? "我军" : "友军" : "敌军";
        p.Tint = Count > 2 ? CountryColor(i, _edit[i]) : null;
        p.Unit = SizeK;
        p.Set(s, s.Funds, Roster(s));

        void Select(int k) { _edit[i] = k; Sync(); }
        void Add(string nat)
        {
            if (Count >= 8) return;
            team.Add(NewMember(i, nat));
            Select(team.Count - 1);
        }
        void Remove()
        {
            if (team.Count < 2) return;
            team.Remove(s);
            Select(0);
        }
        void Command()
        {
            team.Remove(s);
            team.Insert(0, s);
            Select(0);
        }
        Alliance.Show(p.Tools, _sh, mine, team.Select(q => q.Nat).ToArray(), _edit[i],
            Db.Nations(C0.Era).Select(n => n.Key), Short, Select, Add, Remove, Command, Count >= 8);
    }

    void Trim()
    {
        for (int i = 0; i < 2; i++)
            foreach (var s in _teams[i])
                if (Skirmish.CostOf(s.Army) > Budget(i)) s.Army = FillOf(i, s, "bal");
    }

    int Slot(int team, int side) => side - (team == C0.Me ? 0 : _teams[C0.Me].Count);
    string SlotName(int team, int j)
    {
        var members = _teams[team].Select(s => s.Nat).ToArray();
        return Alliance.MemberLabel(members, j, Short(members[j]));
    }

    // 阵地始终先排南队再排北队。玩家在北侧时，索引要跳过南队的所有国家。
    Skirmish.Options Opts(out int me)
    {
        var o = new Skirmish.Options
        {
            Map = Skirmish.Map(C0.Map), Seed = ++_seed, Rule = C0.Rule == "open" ? Rule.Meet : Rule.Hold,
            Minutes = C0.Minutes, Sky = Enum.Parse<Sky>(C0.Sky), Hour = C0.Hour
        };
        me = C0.Me == 0 ? 0 : _teams[1].Count;
        for (int pos = 0; pos < 2; pos++)
        {
            int i = pos == 0 ? C0.Me : 1 - C0.Me;
            for (int j = 0; j < _teams[i].Count; j++)
            {
                var s = _teams[i][j];
                bool human = i == 0 && j == 0;
                bool repeated = _teams[i].Count(m => m.Nat == s.Nat) > 1;
                bool mirror = _teams[1 - i].Any(m => m.Nat == s.Nat);
                string name = repeated || mirror ? SlotName(i, j) + (mirror ? (i == 0 ? "（我方）" : "（敌方）") : "") : null;
                o.Sides.Add(new Skirmish.Side
                {
                    Name = name, Nation = s.Nat, Era = C0.Era, Funds = Budget(i), Size = SizeK, Army = s.Army,
                    Team = i, Human = human, Skill = i == 0 ? 1 : C0.Skill,
                    Attacker = C0.Rule == (i == 0 ? "me" : "foe")
                });
            }
        }
        if (Count == 2 && o.Sides[0].Nation == o.Sides[1].Nation)
            foreach (var s in o.Sides) s.Name = Db.Nat[s.Nation].Name + (s.Human ? "（我）" : "（敌）");
        return o;
    }

    Color CountryColor(int i, int j) => BrawlPage.Pal[j == 0 ? i : (i == 0 ? 1 : _teams[0].Count) + j];

    Color[] ColorsOf(Skirmish.Options o)
    {
        if (o.Sides.Count > 2)
        {
            // 大乱斗的八色。两队主国固定为蓝、红；每个盟国有自己的一色。
            return o.Sides.Select((s, k) => CountryColor(s.Team, Slot(s.Team, k))).ToArray();
        }
        var pair = Match.Pair(ArmyPane.CssCol(Db.Nat[_teams[0][0].Nat]), ArmyPane.CssCol(Db.Nat[_teams[1][0].Nat]));
        return C0.Me == 0 ? pair : [pair[1], pair[0]];
    }
}
