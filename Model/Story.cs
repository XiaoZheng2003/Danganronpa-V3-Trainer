using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace V3Studio
{
    internal sealed class StoryItem
    {
        internal int Id,Price,Cost;
        internal bool IsTrial;
        private string source;
        internal string Name{get=>Locale.Name(IsTrial?"trial":"presents",Id,source);set=>source=value;}
        internal bool Gift;
        public override string ToString()=>Name;
    }

    internal static class StoryCatalog
    {
        internal static readonly SortedDictionary<int,StoryItem> Presents=new SortedDictionary<int,StoryItem>();
        internal static readonly SortedDictionary<int,StoryItem> Trial=new SortedDictionary<int,StoryItem>();
        internal static string Person(int index)=>Catalog.Name(index+1);
        internal static string[] Difficulty=>new[]{Locale.T("简单"),Locale.T("普通"),Locale.T("困难")};
        internal static readonly int[] Special={129,141,142};
        static StoryCatalog()
        {
            using(var stream=typeof(StoryCatalog).Assembly.GetManifestResourceStream("V3Studio.Story"))
            using(var reader=new StreamReader(stream,new UTF8Encoding(false,true)))
            {
                string line;bool trial=false;
                while((line=reader.ReadLine())!=null)
                {
                    if(line.StartsWith("[")){trial=line=="[trial]";continue;}
                    var v=line.Split('\t');
                    int id=int.Parse(v[0],CultureInfo.InvariantCulture);
                    var item=new StoryItem{Id=id,IsTrial=trial,Name=v[1],Price=int.Parse(v[2],CultureInfo.InvariantCulture),
                        Cost=int.Parse(v[3],CultureInfo.InvariantCulture),Gift=!trial && v[3]=="1"};
                    (trial?Trial:Presents).Add(id,item);
                }
            }
            GameData.Check(Presents.Count==116 && Trial.Count==48,Locale.T("内置本篇数据表缺失。"));
        }
    }

    internal sealed partial class GameData
    {
        // Save offsets, not process offsets. The game stores the 16-bit level and
        // skill capacity separately. Do not overwrite their adjacent fields.
        internal const int StoryVersion=0x598,MonoSummary=0x590,Logic=0x5EC,ActionDifficulty=0x5EE,
            Hero=0x2982,StoryLevel=0x2984,Experience=0x2988,SkillCapacity=0x2994,FriendPoints=0x2996,
            Mono=0x2BAE,GiftOrder=0x2EE4,GiftStock=0x30E4,GiftMissing=0x32E4,
            KaedeBond=0x334C,ShuichiBond=0x338C,Love=0x33F4,Casino=0xB458,
            EquippedTrial=0xB51C,KnownTrial=0xB524;
        internal const int MaxCasino=999999999,MaxXp=168500;
        internal int H(int offset)=>BitConverter.ToUInt16(Data,offset);
        private void Half(int offset,int n)
        {
            Check(n>=0 && n<=65535,Locale.T("数值超出范围。"));
            Data[offset]=(byte)n;Data[offset+1]=(byte)(n>>8);
        }
        internal bool HasStory=>
            (N(StoryVersion)==6 || N(StoryVersion)==7) && (H(Hero)==0 || H(Hero)==15) &&
            H(StoryLevel)>=1 && H(StoryLevel)<=99 && N(Experience)>=0 && N(Experience)<=MaxXp &&
            H(SkillCapacity)<=99 && H(Logic)<=2 && H(ActionDifficulty)<=2 &&
            H(Mono)<=999 && H(FriendPoints)<=999 && N(Casino)>=0 && N(Casino)<=MaxCasino;
        internal bool CanEdit=>Ready || HasStory;
        internal static int Threshold(int level)
        {
            Range(level,1,99,Locale.T("等级"));
            return Math.Min(level-1,5)*500+Math.Max(0,Math.Min(44,level-6))*1000
                +Math.Max(0,Math.Min(25,level-50))*2000+Math.Max(0,level-75)*3000;
        }
        internal static int LevelFor(int xp)
        {
            Range(xp,0,MaxXp,Locale.T("累计经验"));
            int level=1;while(level<99 && xp>=Threshold(level+1))level++;
            return level;
        }
        internal void SetExperience(int xp)
        {
            int level=LevelFor(xp);
            Put(Experience,xp);Half(StoryLevel,level);Half(SkillCapacity,level);
        }
        internal void SetStoryLevel(int level)
        {
            if(level!=H(StoryLevel) || level!=LevelFor(N(Experience)))SetExperience(Threshold(level));
        }
        internal void SetCoins(int value)
        {
            Range(value,0,999,Locale.T("黑白熊徽章"));
            if(!Live)
            {
                // The slot has a numeric summary and a localized first line.
                // Replace just the matching decimal number, preserving other text.
                string old=TextAt(256,1024);
                var match=Regex.Match(old,@"\A[ \t　]*(?:黑白熊徽章|黑白熊徽張|モノクマメダル|Monocoins?)[ \t　:：]*(?<amount>[0-9]{1,3})(?![0-9:])",
                    RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
                var part=match.Groups["amount"];
                if(match.Success && int.Parse(part.Value,CultureInfo.InvariantCulture)==H(MonoSummary))
                {
                    string label=old.Remove(part.Index,part.Length).Insert(part.Index,value.ToString(CultureInfo.InvariantCulture));
                    byte[] utf=Encoding.UTF8.GetBytes(label);
                    int len=Encoding.UTF8.GetByteCount(old);
                    Check(len<1024 && utf.Length<1024 && (utf.Length<=len || Data.Skip(256+len).Take(utf.Length-len+1).All(x=>x==0)),
                        Locale.T("存档摘要没有足够空间更新徽章数。"));
                    Array.Clear(Data,256,Math.Max(len,utf.Length)+1);
                    Buffer.BlockCopy(utf,0,Data,256,utf.Length);
                }
                Half(MonoSummary,value);
            }
            Half(Mono,value);
        }
        internal void SetCasino(int n)=>Put(Casino,Range(n,0,MaxCasino,Locale.T("赌场代币")));
        internal void SetFragments(int n)=>Half(FriendPoints,Range(n,0,999,Locale.T("羁绊碎片")));
        internal void SetDifficulty(int offset,int level)
        {
            Check(offset==Logic || offset==ActionDifficulty,Locale.T("难度类型无效。"));
            Half(offset,Range(level,0,2,Locale.T("难度")));
        }
        internal int Affection(int i)=>N(Love+Range(i,1,15,Locale.T("约会对象"))*4);
        internal void SetAffection(int i,int amount)
        {
            Range(Affection(i),0,100,Locale.T("原好感度"));
            Put(Love+i*4,Range(amount,0,100,Locale.T("好感度")));
        }
        internal int Bond(int who,bool kaede)=>H((kaede?KaedeBond:ShuichiBond)+2*who);
        internal void SetBond(int who,bool kaede,int stage)
        {
            Range(who,kaede?0:1,kaede?14:15,Locale.T("交流对象"));
            int cap=kaede?3:6;
            Range(Bond(who,kaede),0,cap,Locale.T("原羁绊阶段"));
            Half((kaede?KaedeBond:ShuichiBond)+2*who,Range(stage,0,cap,Locale.T("羁绊阶段")));
        }
        internal bool Learned(int i)=>Flag(KnownTrial,i);
        internal bool Equipped(int i)=>Flag(EquippedTrial,i);
        private bool Flag(int at,int i)=>(Data[at+i/8]&(1<<(i%8)))!=0;
        internal void Learn(int i)
        {
            Range(i,0,47,Locale.T("辩论技能"));
            Data[KnownTrial+i/8]|=(byte)(1<<(i%8));
        }
        internal int Quantity(int id)=>H(GiftStock+id*2);
        private List<int> GiftList()
        {
            var items=new List<int>();bool end=false;
            for(int i=0;i<256;i++)
            {
                int id=H(GiftOrder+i*2);
                if(id==65535){end=true;continue;}
                Check(!end && id<143 && !items.Contains(id),Locale.T("礼物顺序异常，已阻止修改。"));
                items.Add(id);
            }
            return items;
        }
        internal bool Listed(int id)
        {
            for(int i=0;i<256;i++)
            {
                int n=H(GiftOrder+i*2);if(n==65535)break;if(n==id)return true;
            }
            return false;
        }
        internal void SetPresent(int id,int amount)
        {
            Check(StoryCatalog.Presents.ContainsKey(id),Locale.T("仅支持普通礼物及指定消耗品。"));
            Range(amount,1,999,Locale.T("物品数量"));Range(Quantity(id),0,999,Locale.T("原物品数量"));
            var order=GiftList();
            if(!order.Contains(id))Half(GiftOrder+order.Count*2,id);
            Half(GiftStock+id*2,amount);
            Data[GiftMissing+id/8]&=(byte)~(1<<(id%8));
        }
        internal void Supply(bool special,int amount)
        {
            foreach(var item in StoryCatalog.Presents.Values)
                if(special?StoryCatalog.Special.Contains(item.Id):item.Gift)
                    SetPresent(item.Id,Math.Max(Quantity(item.Id),amount));
        }
    }
}
