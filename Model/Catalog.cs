using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace V3Studio
{
    internal sealed class Person
    {
        internal int Id, Growth, Index;
        internal string Name;
        internal string Series => Id < 100 ? "V3" : Id < 120 ? "初代" : "二代";
        internal string Type => new [] { "运动", "智力", "综艺" }[Growth / 3];
        public override string ToString() => Name;
    }

    internal sealed class Skill
    {
        internal int First;
        internal string Name;
        internal int[] Cost;
        internal int[][] Fragments;
        internal int Price(int color,int fromLevel,int toLevel)
        {
            if(First==0 || fromLevel>=toLevel)return 0;
            return Fragments[color].Skip(fromLevel).Take(toLevel-fromLevel).Sum();
        }
        internal int Id(int lv) => First == 0 ? 0 : First + lv - 1;
        public override string ToString() => Name;
    }

    internal sealed class Item
    {
        internal int Id, Kind;
        internal string Name;
        internal int[] Percent;
        internal int CraftPrice,UnlockFloor;
        internal int[] Recipe=new int[0];
        internal string Location;
        internal bool Craftable=>Kind!=6 && Recipe.Length==10 && Recipe[0]!=0;
        internal IEnumerable<KeyValuePair<int,int>> Ingredients()
        {
            for(int j=0;j<Recipe.Length;j+=2)
                if(Recipe[j]!=0 && Recipe[j+1]>0)yield return new KeyValuePair<int,int>(Recipe[j],Recipe[j+1]);
        }
        public override string ToString() => Name;
        internal string Bonus => string.Join("   ", Percent.Select((v, i) => v == 0 ? null :
            Catalog.Stats[i] + (v > 0 ? " +" : " ") + v + "%").Where(x => x != null));
    }

    internal static class Catalog
    {
        internal static readonly string[] Stats = { "发言力", "集中力", "臂力", "体力", "智力", "耐力", "敏捷", "幸运" };
        internal static readonly string[] Ranks = { "N", "S", "U" };
        internal static readonly string[] Slots = { "全部", "武器", "头部", "身体", "鞋子", "饰品", "素材" };
        internal static readonly string[] Shards = { "红色碎片", "蓝色碎片", "绿色碎片" };
        internal static readonly string[] BoardCards = { "0 进", "1 进", "2 进", "3 进", "4 进", "5 进", "6 进", "倍进", "希望", "邂逅", "告别", "跳高", "换线", "直进", "成功", "双倍" };
        internal static readonly Dictionary<int, Person> People = new Dictionary<int, Person>();
        internal static readonly List<Person> Cards = new List<Person>();
        internal static readonly List<Skill> Skills = new List<Skill>();
        internal static readonly Dictionary<int, Item> Items = new Dictionary<int, Item>();
        internal static readonly Dictionary<int, Skill> SkillById = new Dictionary<int, Skill>();
        internal static readonly string[] Builds = { "暴击输出", "冰系群攻", "团队治疗", "防御支援", "素材与 G" };
        internal static readonly int[][] BuildIds = {
            new[] { 20, 50, 80, 480, 490 }, new[] { 150, 160, 220, 500, 510 },
            new[] { 310, 320, 330, 370, 560 }, new[] { 90, 100, 550, 560, 570 },
            new[] { 20, 50, 480, 580, 590 }
        };
        private static readonly int[][] Start = {
            new[]{20,10,5,3,1,2,2,2}, new[]{25,15,2,5,1,4,1,2}, new[]{18,15,4,2,1,1,5,3},
            new[]{10,25,1,2,5,3,2,1}, new[]{15,20,3,2,4,2,2,1}, new[]{15,20,1,2,4,2,4,3},
            new[]{15,25,1,3,2,5,2,1}, new[]{18,18,2,2,2,4,4,3}, new[]{18,18,1,2,3,3,4,7}
        };
        private static readonly int[][] End = {
            new[]{216,108,150,100,50,75,75,75}, new[]{270,162,75,150,50,125,50,75}, new[]{175,162,125,75,50,50,150,100},
            new[]{108,270,50,75,150,100,75,50}, new[]{162,216,100,75,125,75,75,50}, new[]{162,216,50,75,125,75,125,100},
            new[]{162,270,50,100,75,150,75,50}, new[]{175,175,75,75,75,125,125,100}, new[]{175,175,50,75,100,100,125,201}
        };
        internal static float Growth(int id, int stat, int level)
        {
            int g = People[id].Growth;
            int a = Start[g][stat], z = End[g][stat];
            if (stat < 2)
                return (float)Math.Round(a + (level - 1) * (a == 18 ? 1.6 : a / 10.0), MidpointRounding.ToEven);
            return (float)(a + (z - a) * (level - 1) / 98.0);
        }
        static int[] Numbers(string s) => s.Split(',').Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        internal static string Name(int id) => id == 0 ? "空位" : People.TryGetValue(id, out var p) ? p.Name : "未知角色 " + id;
        internal static string ItemName(int id) => id == 0 ? "未装备" : Items.TryGetValue(id, out var p) ? p.Name : "物品 " + id;
        internal static int SkillLevel(int id) => id < 1 ? 0 : (id - 1) % 10 + 1;
        internal static string SkillName(int id) => id == 0 ? "空" : SkillById.TryGetValue(id, out var s) ?
            s.Name + " Lv." + SkillLevel(id) : "技能 " + id;
        static Catalog()
        {
            var none = new Skill { First = 0, Name = "空技能栏", Cost = new int[10] };
            Skills.Add(none);
            SkillById.Add(0, none);
            using (var stream = typeof(Catalog).Assembly.GetManifestResourceStream("V3Studio.Catalog"))
            using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
            {
                string section = "", line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0) continue;
                    if (line.StartsWith("[")) { section = line; continue; }
                    string[] v = line.Split('\t');
                    int id = int.Parse(v[0], CultureInfo.InvariantCulture);
                    switch (section)
                    {
                        case "[chars]":
                            var p = new Person { Id = id, Growth = int.Parse(v[2]), Name = v[1],
                                Index = id == 118 ? People[117].Index : Cards.Count + 1 };
                            People.Add(id, p);
                            if (id != 118) Cards.Add(p);
                            break;
                        case "[skills]":
                            var skill = new Skill { First = id, Name = v[1], Cost = Numbers(v[2]), Fragments=new[]{Numbers(v[3]),Numbers(v[4]),Numbers(v[5])} };
                            Skills.Add(skill);
                            for (int i = 0; i < 10; i++) SkillById.Add(id + i, skill);
                            break;
                        case "[eq]":
                            Items.Add(id, new Item { Id = id, Name = v[1], Kind = int.Parse(v[2]), Percent = Numbers(v[3]), CraftPrice = int.Parse(v[4]), UnlockFloor = int.Parse(v[5]), Recipe=Numbers(v[6]) });
                            break;
                        case "[mat]":
                            Items.Add(id, new Item { Id = id, Name = v[1], Kind = 6, Percent = new int[8], Location=v[2] });
                            break;
                        default: throw new InvalidDataException("内置数据表无效。");
                    }
                }
            }
            if (Cards.Count != 53 || Skills.Count != 50 || Items.Count != 400) throw new InvalidDataException("内置数据不完整。");
        }
    }
}