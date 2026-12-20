using System;
using System.Collections.Generic;
using System.Linq;
using static V3Studio.GameData;

namespace V3Studio
{
    internal static partial class Changes
    {
        // Rebuild the complete prefix from typed operations. This also verifies
        // paired values, legitimate item insertions and all adjacent flag bits.
        private static void StoryFields(GameData a,GameData b,List<FieldEdit> fields)
        {
            bool different=false;
            for(int i=0;i<GameLink.Origin;i++)if(a.Data[i]!=b.Data[i]){different=true;break;}
            if(!different)return;
            Check(a.HasStory && b.HasStory,Locale.T("没有可编辑的本篇记录。"));
            var c=a.Copy();
            if(a.H(Mono)!=b.H(Mono) || (!a.Live && a.H(MonoSummary)!=b.H(MonoSummary)))c.SetCoins(b.H(Mono));
            if(a.N(Casino)!=b.N(Casino))c.SetCasino(b.N(Casino));
            if(a.H(FriendPoints)!=b.H(FriendPoints))c.SetFragments(b.H(FriendPoints));
            if(a.N(Experience)!=b.N(Experience) || a.H(StoryLevel)!=b.H(StoryLevel) || a.H(SkillCapacity)!=b.H(SkillCapacity))
                c.SetExperience(b.N(Experience));
            foreach(int k in new[]{Logic,ActionDifficulty})if(a.H(k)!=b.H(k))c.SetDifficulty(k,b.H(k));
            for(int i=0;i<16;i++)
            {
                if(i>0 && a.Affection(i)!=b.Affection(i))c.SetAffection(i,b.Affection(i));
                foreach(bool ke in new[]{false,true})if(a.Bond(i,ke)!=b.Bond(i,ke))c.SetBond(i,ke,b.Bond(i,ke));
            }
            for(int i=0;i<48;i++)if(!a.Learned(i) && b.Learned(i))c.Learn(i);
            for(int i=0;i<256;i++)
            {
                int id=b.H(GiftOrder+2*i);
                if(id==65535)break;
                if(!StoryCatalog.Presents.ContainsKey(id))continue;
                int mask=1<<(id%8),pos=GiftMissing+id/8;
                if(a.Quantity(id)!=b.Quantity(id) || !a.Listed(id) || ((a.Data[pos]^b.Data[pos])&mask)!=0)
                    c.SetPresent(id,b.Quantity(id));
            }
            for(int i=0;i<GameLink.Origin;i++)
                if(c.Data[i]!=b.Data[i])throw new System.IO.InvalidDataException(Locale.T("本篇数据含未确认字段，已停止。"));
            void Emit(int at,int size)
            {
                for(int j=0;j<size;j++)if(a.Data[at+j]!=b.Data[at+j])
                {
                    fields.Add(new FieldEdit(at,size,a.Data,b.Data));break;
                }
            }
            if(!a.Live){Emit(256,1024);Emit(MonoSummary,2);}
            foreach(var region in StoryRegions)
                for(int at=region.Item1;at<region.Item1+region.Item2;at+=region.Item3)Emit(at,region.Item3);
        }
        // Only this list can be transferred between the main game and a live snapshot.
        internal static readonly Tuple<int,int,int>[] StoryRegions={
            Tuple.Create(Logic,4,2),Tuple.Create(StoryLevel,2,2),Tuple.Create(Experience,4,4),
            Tuple.Create(SkillCapacity,4,2),Tuple.Create(Mono,2,2),Tuple.Create(Casino,4,4),
            Tuple.Create(KaedeBond,30,2),Tuple.Create(ShuichiBond+2,30,2),Tuple.Create(Love+4,60,4),
            Tuple.Create(KnownTrial,6,1),Tuple.Create(GiftStock,286,2),Tuple.Create(GiftMissing,18,1),
            Tuple.Create(GiftOrder,512,2)
        };
        private static void StoryReport(GameData a,GameData b,Action<string,string,object,object> line)
        {
            if(!a.HasStory || !b.HasStory)return;
            line(Locale.T("本篇"),Locale.T("黑白熊徽章"),a.H(Mono),b.H(Mono));
            line(Locale.T("本篇"),Locale.T("赌场代币"),a.N(Casino),b.N(Casino));
            line(Locale.T("本篇"),Locale.T("羁绊碎片"),a.H(FriendPoints),b.H(FriendPoints));
            line(Locale.T("本篇"),Locale.T("等级"),a.H(StoryLevel),b.H(StoryLevel));
            line(Locale.T("本篇"),Locale.T("累计经验"),a.N(Experience),b.N(Experience));
            line(Locale.T("本篇"),Locale.T("技能栏容量"),a.H(SkillCapacity),b.H(SkillCapacity));
            var names=StoryCatalog.Difficulty;
            line(Locale.T("本篇"),Locale.T("推理难度"),names[a.H(Logic)],names[b.H(Logic)]);
            line(Locale.T("本篇"),Locale.T("动作难度"),names[a.H(ActionDifficulty)],names[b.H(ActionDifficulty)]);
            for(int i=0;i<16;i++)
            {
                string name=StoryCatalog.Person(i);
                if(i>0)line(Locale.T("红鲑鱼 · 好感度"),name,a.Affection(i),b.Affection(i));
                line(Locale.T("赤松篇 · 羁绊"),name,a.Bond(i,true),b.Bond(i,true));
                line(Locale.T("最原篇 · 羁绊"),name,a.Bond(i,false),b.Bond(i,false));
            }
            foreach(var entry in StoryCatalog.Trial.Values)
                if(a.Learned(entry.Id)!=b.Learned(entry.Id))line(Locale.T("辩论技能"),entry.Name,Locale.T("未习得"),Locale.T("已习得"));
            foreach(var entry in StoryCatalog.Presents.Values)
            {
                int i=entry.Id;
                string amount(GameData g)=>g.Quantity(i)>0 && (!g.Listed(i) || (g.Data[GiftMissing+i/8]&(1<<(i%8)))!=0)
                    ?g.Quantity(i)+Locale.T(" · 未列出"):g.Quantity(i).ToString();
                line(i>=141?Locale.T("红鲑鱼"):Locale.T("礼物"),entry.Name,amount(a),amount(b));
            }
        }
    }
}
