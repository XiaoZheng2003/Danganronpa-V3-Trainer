using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace V3Studio
{
    // A save is a fixed-size snapshot. Preserve every unrecognized byte.
    internal sealed partial class GameData
    {
        internal const int FileSize = 0x443E8, Gold = 0xB53C, FloorRecord = 0xB548,
            Roster = 0xB54C, Stride = 0x94, CardFlags = 0x112F8, NextItem = 0x11330,
            Bag = 0x11334, BagSize = 6008, BagEnd = 0x1B77C, MaterialBag = 0x1A004,
            BoardFlag = 0x2B534, YearIndex = 0x2B538, MonthIndex = 0x2B53C,
            Shards = 0x2B560, BoardPosition = 0x2B56C, Student = 0x2B574, Hand = 0x2B628,
            Team = 0x2E1AC, TeamEnd = Team + Stride*4, DungeonLevel = 0x2C53C;
        internal const int GoldCap = 9999999;
        internal readonly byte[] Data;
        internal readonly bool Live;
        internal readonly GameLink.BoardBinding Board;
        internal readonly GameLink.DungeonBinding Dungeon;
        internal readonly object LiveSession;
        // Extra fields in the cleared, synthetic live snapshot only. The file
        // format has one G balance and never uses these as money offsets.
        internal const int LiveWallet=LiveHandEnd, LiveDisplay=LiveWallet+4, LiveDataEnd=LiveDisplay+4;
        internal readonly GameLink.GachaBinding Gacha;
        internal bool InGacha=>Live && Gacha!=null;
        internal bool GoldMismatch=>InGacha && (N(Gold)!=N(LiveWallet) || N(Gold)!=N(LiveDisplay));
        internal bool InDungeon => Dungeon!=null;
        internal GameData(byte[] data, bool live = false, GameLink.BoardBinding board = null, GameLink.DungeonBinding dungeon=null,object liveSession=null,GameLink.GachaBinding gacha=null)
        {
            Check(data != null && data.Length == FileSize, Locale.T("文件长度不符。请选择 Steam 电脑版 279,528 字节的正式版存档。"));
            Data = data;
            Live = live;
            Board = board;
            Dungeon = dungeon;
            LiveSession = liveSession;
            Gacha = gacha;
        }
        internal GameData Copy() => new GameData((byte[])Data.Clone(), Live, Board, Dungeon, LiveSession, Gacha);
        internal static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidDataException(message);
        }
        internal static int Range(int value, int min, int max, string name)
        {
            Check(value >= min && value <= max, name + Locale.T(" 应在 ") + min + Locale.T(" 到 ") + max + Locale.T(" 之间。"));
            return value;
        }
        internal int N(int o) => BitConverter.ToInt32(Data, o);
        internal float F(int o) => BitConverter.ToSingle(Data, o);
        private void Put(int o, int value) => Buffer.BlockCopy(BitConverter.GetBytes(value), 0, Data, o, 4);
        private void PutF(int o, float value) => Buffer.BlockCopy(BitConverter.GetBytes(value), 0, Data, o, 4);
        internal string TextAt(int o, int size)
        {
            int end = Array.IndexOf(Data, (byte)0, o, size);
            return new UTF8Encoding(false, true).GetString(Data, o, (end < 0 ? o + size : end) - o);
        }
        internal bool Ready => N(Bag) == 300 && N(MaterialBag) == 300;
        // The save stores a suspension flag, a zero-based year and a separate month.
        // BoardPosition is a pair of map nodes. Neither is a calendar field.
        internal int BoardTurn => N(YearIndex)*12 + N(MonthIndex);
        internal bool HasBoard => Ready && (!Live || Board!=null) && N(BoardFlag)==1
            && N(YearIndex)>=0 && N(YearIndex)<3 && N(MonthIndex)>=0 && N(MonthIndex)<12
            && Catalog.People.ContainsKey(N(Student)) && N(Student+12)==-1
            && N(Student+4) >= 1 && N(Student+4) <= 99
            && N(Student+8) >= 0 && N(Student+8) <= 2 && N(Student+60)>0 && N(Student+72)>0;
        internal int CardCount => Enumerable.Range(0, 53).Sum(i => Bits(Data[CardFlags+i] & 7));
        private static int Bits(int x) => (x&1)+((x>>1)&1)+((x>>2)&1);
        internal static GameData Load(byte[] data)
        {
            var result = new GameData(data);
            string title = result.TextAt(0,128).Normalize(NormalizationForm.FormKC);
            Check(new[] { "新枪弹辩驳V3", "新槍彈辯駁V3", "ニューダンガンロンパV3", "Danganronpa V3", "新弹丸论破V3" }
                 .Any(x => title.StartsWith(x, StringComparison.OrdinalIgnoreCase)) &&
                 title.IndexOf("demo", StringComparison.OrdinalIgnoreCase) < 0 && !title.Contains("体验版") && !title.Contains("体験版"),
                 Locale.T("未识别为《新枪弹辩驳 V3》正式版存档，已停止。"));
            Check(data[0x581] >= 1 && data[0x581] <= 12 && data[0x582] >= 1 && data[0x582] <= 31
                && data[0x583] < 24 && data[0x584] < 60 && data[0x585] < 60,
                Locale.T("存档日期格式不匹配，已停止。"));
            if (result.Ready) result.Validate();
            else Check(result.N(Bag) == 0 && result.N(MaterialBag) == 0, Locale.T("物品栏结构不完整，已停止。"));
            return result;
        }
        internal void Validate()
        {
            if(!Ready)
            {
                Check(HasStory && N(Bag)==0 && N(MaterialBag)==0,Locale.T("此槽没有可用的本篇或育成记录。"));
                return;
            }
            Range(N(Gold), 0, 999999999, Locale.T("持有 G"));
            if(InGacha)
            {
                Range(N(LiveWallet),0,999999999,Locale.T("钱包 G"));
                Range(N(LiveDisplay),0,999999999,Locale.T("抽卡显示 G"));
            }
            Range(N(FloorRecord), 0, 101, Locale.T("最深层记录"));
            Range(N(NextItem), 0, int.MaxValue - 10000, Locale.T("库存序号"));
            for (int k=0; k<=6; k++)
            {
                int p=Bag+BagSize*k;
                Check(N(p)==300, Locale.T("存档的物品栏容量不符。"));
                Range(N(p+4),0,300,Locale.T("物品栏数量"));
            }
            for (int index=1;index<=53;index++)
                for(int slot=0;slot<3;slot++)
                {
                    int p = Address(index,slot), id = N(p);
                    if (id == 0) continue;
                    Check(Catalog.People.TryGetValue(id,out var person) && person.Index == index && N(p+12)==slot,
                        Locale.T("育成角色与保存栏位不匹配，已停止。"));
                    ValidatePerson(p);
                }
            foreach (int p in Party())
            {
                Check(Catalog.People.ContainsKey(N(p)) && N(p+12)>=0 && N(p+12)<=2, Locale.T("无法识别队员的育成栏位。"));
                ValidatePerson(p);
            }
            Check(N(Roster)==0 && N(Roster+4)==1, Locale.T("育成列表标识不符。"));
            if (HasBoard) ValidatePerson(Student);
        }
        private void ValidatePerson(int p)
        {
            Range(N(p+4),1,99,Locale.T("等级"));
            Range(N(p+8),0,2,Locale.T("稀有度"));
            for(int j=0;j<8;j++)
            {
                double v = Base(p,j)+Extra(p,j);
                Check(!double.IsNaN(v) && !double.IsInfinity(v) && v>-100000 && v<1000000, Locale.T("角色属性格式异常。"));
            }
            for(int j=0;j<5;j++) Range(N(p+128+4*j),0,600,Locale.T("技能编号"));
        }
        internal static int Address(int index,int slot) => Roster + (index*3+slot)*Stride;
        internal IEnumerable<int> Graduates()
        {
            for(int i=3;i<162;i++)
            {
                int p=Roster+i*Stride;
                if(N(p)!=0) yield return p;
            }
        }
        internal IEnumerable<int> Party()
        {
            for(int p=Team;p<TeamEnd;p+=Stride)
                if(N(p)!=0) yield return p;
        }
        internal int Master(int p)
        {
            if (p < Team || p >= TeamEnd || !Catalog.People.TryGetValue(N(p), out var person)) return p;
            int m = Address(person.Index, N(p+12));
            return N(m)==N(p) && N(m+12)==N(p+12) ? m : p;
        }
        internal int Partner(int p) => Party().FirstOrDefault(x=>Master(x)==p);
        internal string Label(int p) => Catalog.Name(N(p)) + (p==Student ? Locale.T(" · 本局") : " #" + (N(p+12)+1));
        internal static int BaseAt(int j) => j<2 ? 60+12*j : 80+8*(j-2);
        internal float Base(int p,int j) => j<2 ? N(p+BaseAt(j)) : F(p+BaseAt(j));
        internal float Extra(int p,int j) => j<2 ? N(p+BaseAt(j)+4) : F(p+BaseAt(j)+4);
        internal int Total(int p,int j) => (int)Math.Floor(Base(p,j)+Extra(p,j)+0.00001);
        internal int EquipBonus(int p,int j)
        {
            int pct=0;
            for(int i=0;i<5;i++)
            {
                int id=N(p+20+8*i);
                if (Catalog.Items.TryGetValue(id,out var item)) pct+=item.Percent[j];
            }
            return pct;
        }
        internal int Effective(int p,int j)
        {
            double total=Base(p,j)+Extra(p,j);
            return Math.Max(1,Math.Min(999,(int)Math.Floor(total*(100+EquipBonus(p,j))/100.0+0.00001)));
        }
        internal int[] Skills(int p) => Enumerable.Range(0,5).Select(j=>N(p+128+j*4)).ToArray();
        private IEnumerable<int> Mirrors(int at)
        {
            // The running RPG keeps the deployed unit separate from its graduate.
            int p=InDungeon?at:Master(at);
            Check((p==Student && HasBoard) || (p>=Roster+Stride*3 && p<Roster+162*Stride && (p-Roster)%Stride==0)
                || (p>=Team && p<TeamEnd && (p-Team)%Stride==0), Locale.T("没有有效的角色记录。"));
            Check(Catalog.People.ContainsKey(N(p)), Locale.T("空栏位不能直接编辑。"));
            yield return p;
            if(!InDungeon && p<Student)
                foreach(int t in Party()) if(Master(t)==p) yield return t;
        }
        internal void SetGold(int g)
        {
            Check(!InGacha || Gacha.Ready,Locale.T("请先回到选择抽卡次数的菜单，等抽卡和保存结束。"));
            Put(Gold,Range(g,0,GoldCap,Locale.T("持有 G")));
            if(InGacha){Put(LiveWallet,g);Put(LiveDisplay,g);}
        }
        internal void Unlock(Person person,int mask)
        {
            int i=CardFlags+person.Index-1;
            Data[i]|=(byte)Range(mask,1,7,Locale.T("卡片种类"));
        }
        internal void SetRank(int at,int rank)
        {
            Range(rank,0,2,Locale.T("稀有度"));
            foreach(int p in Mirrors(at)) Put(p+8,rank);
            if(!InDungeon || at<Team)Unlock(Catalog.People[N(at)],1<<rank);
        }
        internal void SetLevel(int at,int level)
        {
            Range(level,1,99,Locale.T("等级"));
            foreach(int p in Mirrors(at))
            {
                Put(p+4,level);
                for(int j=0;j<8;j++)
                {
                    float value=Catalog.Growth(N(p),j,level);
                    if(j<2) Put(p+BaseAt(j),(int)value); else PutF(p+BaseAt(j),value);
                    if(value+Extra(p,j)<1) SetTotalRaw(p,j,1);
                    if(value+Extra(p,j)>999) SetTotalRaw(p,j,999);
                }
                HealRaw(p);
            }
        }
        private void SetTotalRaw(int p,int j,int total)
        {
            int o=p+BaseAt(j)+4;
            if(j<2) Put(o,total-(int)Base(p,j)); else PutF(o,total-Base(p,j));
            if(j<2) Put(p+56+12*j,Effective(p,j));
        }
        internal void SetTotal(int at,int j,int total)
        {
            Range(j,0,7,Locale.T("属性"));Range(total,1,999,Catalog.Stats[j]);
            foreach(int p in Mirrors(at)) SetTotalRaw(p,j,total);
        }
        internal void Heal(int at)
        {
            foreach(int p in Mirrors(at)) HealRaw(p);
        }
        private void HealRaw(int p)
        {
            Put(p+56,Effective(p,0));Put(p+68,Effective(p,1));
        }
        internal void SetSkills(int at,IEnumerable<int> chosen)
        {
            int[] vals=chosen.Where(x=>x!=0).ToArray();
            Check(vals.Length<=5 && vals.All(x=>Catalog.SkillById.ContainsKey(x)), Locale.T("只能使用 5 个以内的可学习技能。"));
            Check(vals.Select(x=>(x-1)/10).Distinct().Count()==vals.Length,Locale.T("同一种技能只能装备一次。"));
            Array.Sort(vals);
            foreach(int p in Mirrors(at))
                for(int j=0;j<5;j++) Put(p+128+4*j,j<vals.Length?vals[j]:0);
        }
        internal void MaxSkills(int at) => SetSkills(at, Skills(at).Where(x=>x>0).Select(x=>(x-1)/10*10+10));
        internal void Boost(int at,int target)
        {
            SetLevel(at,99);
            for(int j=0;j<8;j++) SetTotal(at,j,target);
        }
        internal void SetShards(int j,int n)
        {
            Check(HasBoard,Locale.T("未检测到育成中的角色。"));
            Put(Shards+4*Range(j,0,2,Locale.T("颜色")), Range(n,0,999,Locale.T("才能碎片")));
        }
        internal void SetTurn(int turn)
        {
            Check(HasBoard,Locale.T("未检测到育成中的角色。"));
            Range(turn,0,35,Locale.T("月份"));
            Check(turn/12==N(YearIndex), Locale.T("只允许在本学年内调整月份，以免跨过考试。"));
            Put(MonthIndex,turn%12);
        }
        internal void AddGraduate(Person person,int slot,int rank,int build)
        {
            Check(!Live && Ready, Locale.T("只能在已初始化的离线存档中添加角色。"));
            Range(slot,0,2,Locale.T("栏位"));Range(rank,0,2,Locale.T("稀有度"));Range(build,0,Catalog.Builds.Length-1,Locale.T("技能组合"));
            int p=Address(person.Index,slot);
            Check(N(p)==0 && N(p+4)==1 && Enumerable.Range(0,Stride/4).All(j=>j==1 || N(p+j*4)==0),
                Locale.T("这个育成栏位并非原始空栏，已停止添加。"));
            Check(!Party().Any(x=>Catalog.People[N(x)].Index==person.Index && N(x+12)==slot), Locale.T("迷宫中已有该栏位的记录。"));
            Put(p,person.Id);Put(p+12,slot);
            for(int j=0;j<5;j++) Put(p+16+8*j,-1);
            SetRank(p,rank); SetLevel(p,99); SetSkills(p,Catalog.BuildIds[build]);
        }
    }
}