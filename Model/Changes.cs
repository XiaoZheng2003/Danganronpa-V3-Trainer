using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace V3Studio
{
    internal sealed class EditSession
    {
        internal GameData Source {get; private set;}
        internal GameData Current {get; private set;}
        private readonly List<Tuple<string,GameData>> undo = new List<Tuple<string,GameData>>();
        private readonly Stack<Tuple<string,GameData>> redo = new Stack<Tuple<string,GameData>>();
        internal bool Dirty {get; private set;}
        internal bool CanUndo => undo.Count!=0;
        internal bool CanRedo => redo.Count!=0;
        internal string Last => CanUndo ? undo[undo.Count-1].Item1 : "";
        internal EditSession(GameData source) { Reset(source); }
        internal void Reset(GameData source)
        {
            Source=source; Current=source;
            undo.Clear();redo.Clear();Dirty=false;
        }
        internal bool Apply(string label,Action<GameData> operation)
        {
            GameData.Check(Current.Ready,"请先打开包含育成进度的存档。");
            var next=Current.Copy();
            operation(next);
            next.Validate();
            if (Changes.Equal(Current.Data,next.Data))return false;
            Changes.Fields(Source,next);
            undo.Add(Tuple.Create(label,Current));
            if(undo.Count>60)undo.RemoveAt(0);
            redo.Clear();
            Current=next;
            Dirty=!Changes.Equal(Source.Data,Current.Data);
            return true;
        }
        internal void Undo()
        {
            if(!CanUndo)return;
            var last=undo[undo.Count-1];undo.RemoveAt(undo.Count-1);
            redo.Push(Tuple.Create(last.Item1,Current));Current=last.Item2;
            Dirty=!Changes.Equal(Source.Data,Current.Data);
        }
        internal void Redo()
        {
            if(!CanRedo)return;
            var last=redo.Pop();
            undo.Add(Tuple.Create(last.Item1,Current)); Current=last.Item2;
            Dirty=!Changes.Equal(Source.Data,Current.Data);
        }
    }
    internal sealed class FieldEdit
    {
        internal readonly int Offset, Length;
        internal readonly byte[] Old, Value;
        internal FieldEdit(int pos,byte[] oldRecord,byte[] newRecord)
        {
            GameData.Check(oldRecord.Length==newRecord.Length,"字段长度不一致。");
            Offset=pos;Length=oldRecord.Length;Old=oldRecord;Value=newRecord;
        }
        internal FieldEdit(int pos,int count, byte[] before,byte[] after)
        {
            Offset=pos;Length=count;
            Old=new byte[count];Value=new byte[count];
            Buffer.BlockCopy(before,pos,Old,0,count);Buffer.BlockCopy(after,pos,Value,0,count);
        }
    }
    internal sealed class ReviewRow
    {
        public string Group {get;set;}
        public string Detail {get;set;}
        public string Before {get;set;}
        public string After {get;set;}
    }
    internal static class Changes
    {
        internal static bool Equal(byte[] a,byte[] b)
        {
            if(a==null || b==null || a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
            return true;
        }
        internal static List<FieldEdit> Fields(GameData a,GameData b)
        {
            GameData.Check(a.Live==b.Live && a.Ready && b.Ready && ReferenceEquals(a.LiveSession,b.LiveSession)
                && GameLink.DungeonBinding.Same(a.Dungeon,b.Dungeon) && GameLink.BoardBinding.Same(a.Board,b.Board),"编辑源不一致。");
            var fields=new List<FieldEdit>();
            for(int i=0;i<GameData.FileSize;)
            {
                int n=i>=GameData.CardFlags && i<GameData.CardFlags+56?1:4;
                if (n==1 ? a.Data[i]!=b.Data[i] : a.N(i)!=b.N(i))
                {
                    GameData.Check(Allowed(a,b,i),"拒绝修改未确认字段 0x"+i.ToString("X")+"。");
                    fields.Add(new FieldEdit(i,n,a.Data,b.Data));
                }
                i+=n;
            }
            return fields;
        }
        private static bool Allowed(GameData a,GameData b,int i)
        {
            if(i==GameData.Gold)return b.N(i)>=0 && b.N(i)<=GameData.GoldCap;
            if(i>=GameData.CardFlags && i<GameData.CardFlags+53)
                return (a.Data[i]&b.Data[i])==a.Data[i] && (a.Data[i]^b.Data[i])<=7;
            if(i>=GameData.Roster+3*GameData.Stride && i<GameData.Roster+162*GameData.Stride)
            {
                int d=(i-GameData.Roster)%GameData.Stride,p=i-d;
                if(a.N(p)==0)return !a.Live && b.N(p)!=0;
                return d==4 || d==8 || d>=56 || (!a.Live && d>=16 && d<56);
            }
            if(i>=GameData.Team && i<GameData.TeamEnd)
            {
                if(a.Live && !a.InDungeon)return false;
                int d=(i-GameData.Team)%GameData.Stride;
                int p=i-d;
                if(a.N(p)!=b.N(p) || a.N(p+12)!=b.N(p+12))
                {
                    int master=b.Master(p);
                    return !a.Live && a.N(p)>0 && a.CanAssign && master!=p && b.SameCharacterData(p,master)
                        && b.Party().Select(t=>Catalog.People[b.N(t)].Index).Distinct().Count()==b.Party().Count();
                }
                return a.N(p)>0 && (d==4 || d==8 || d>=56 || !a.Live && d>=16 && d<56);
            }
            if(i>=GameData.Shards && i<GameData.Shards+12)
                return a.HasBoard && b.N(i)>=0 && b.N(i)<=999;
            if(i==GameData.MonthIndex)return a.HasBoard && b.HasBoard && a.N(GameData.YearIndex)==b.N(GameData.YearIndex);
            if(i>=GameData.Student && i<GameData.Student+GameData.Stride)
            {
                int d=i-GameData.Student;
                return a.HasBoard && b.HasBoard && (d==4 || d==8 || d>=56);
            }
            if(i>=GameData.Hand && i<(a.Live?GameData.LiveHandEnd:GameData.HandEnd))
                return a.AllowsHandChange(b,((i-GameData.Hand)/4)%GameData.HandSlots);
            if(i==GameData.NextItem)return !a.Live && b.N(i)>=a.N(i);
            if(i>=GameData.Bag+GameData.BagSize && i<GameData.BagEnd)
            {
                int kind=(i-GameData.Bag)/GameData.BagSize,k=GameData.Bag+kind*GameData.BagSize;
                if(i==k+4)return !a.Live && b.N(i)>=a.N(i) && b.N(i)<=300;
                if(i<k+8)return false;
                int row=(i-k-8)/20, delta=(i-k-8)%20;
                if(row>=b.N(k+4))return false;
                if(row>=a.N(k+4))return !a.Live;
                if(kind==6)return delta==12 && b.N(i)>=1 && b.N(i)<=99;
                return !a.Live && (delta==12 || delta==16);
            }
            return false;
        }
        internal static List<ReviewRow> Report(GameData a,GameData b)
        {
            var list=new List<ReviewRow>();
            void Line(string group,string label,object before,object after)
            {
                if(!Equals(before,after)) list.Add(new ReviewRow { Group=group,Detail=label,Before=before.ToString(),After=after.ToString() });
            }
            void Character(int p,string group)
            {
                if(b.N(p)==0)return;
                if(a.N(p)==0)Line(group,"新建育成栏","空位",b.Label(p));
                string title=group+b.Label(p);
                Line(title,"等级",a.N(p+4),b.N(p+4));
                Line(title,"稀有度",Catalog.Ranks[a.N(p+8)],Catalog.Ranks[b.N(p+8)]);
                for(int j=0;j<8;j++)
                {
                    int pos=p+GameData.BaseAt(j);
                    if (a.N(pos)!=b.N(pos) || a.N(pos+4)!=b.N(pos+4))
                    {
                        string ChangeDetail(GameData g)=>g.Total(p,j)+"  ("+g.Base(p,j).ToString("0.##")+" "+g.Extra(p,j).ToString("+0.##;-0.##;+0")+")";
                        Line(title,Catalog.Stats[j], ChangeDetail(a),ChangeDetail(b));
                    }
                }
                Line(title,"当前发言力",a.N(p+56),b.N(p+56));
                Line(title,"当前集中力",a.N(p+68),b.N(p+68));
                for(int i=0;i<5;i++)
                {
                    int at=p+16+8*i;
                    string Eq(GameData x)=>x.N(at+4)==0?"未装备":Catalog.ItemName(x.N(at+4))+" #"+x.N(at);
                    Line(title,Catalog.Slots[i+1],Eq(a),Eq(b));
                    int sk=p+128+i*4;
                    Line(title,"技能 "+(i+1),Catalog.SkillName(a.N(sk)),Catalog.SkillName(b.N(sk)));
                }
            }
            Line("迷宫","持有 G",a.N(GameData.Gold),b.N(GameData.Gold));
            foreach(int p in b.Graduates())Character(p,b.InDungeon?"毕业 · ":"");
            foreach(int p in b.Party())
            {
                int ix=(p-GameData.Team)/GameData.Stride+1;
                int n=Enumerable.Range(p,GameData.Stride).Count(i=>a.Data[i]!=b.Data[i]);
                if(n==0)continue;
                if(a.N(p)!=b.N(p) || a.N(p+12)!=b.N(p+12))
                    Line("迷宫编队","第 "+ix+" 位",a.Label(p),b.Label(p));
                else if(b.InDungeon || b.Master(p)==p) Character(p,"队员 "+ix+" · ");
                else Line("队伍同步","第 "+ix+" 位 · "+b.Label(p),"原队员数据","随角色更新");
            }
            if(b.HasBoard)
            {
                Character(GameData.Student,"育成 · ");
                int number=0;
                foreach(int ix in b.OccupiedHand())
                {
                    number++;
                    if(a.HandId(ix)==b.HandId(ix) && a.HandState(ix)==b.HandState(ix) && a.HandEffect(ix)==b.HandEffect(ix))continue;
                    string Face(GameData g)
                    {
                        if(g.HandState(ix)==0)return "空位";
                        var name=Catalog.BoardCards[g.HandId(ix)];
                        return g.EffectMismatch(ix)?name+"（效果为"+Catalog.BoardCards[g.HandEffect(ix)]+"）":name;
                    }
                    Line("育成手牌","手牌 "+number+(a.HandId(ix)==b.HandId(ix)?" · 修复效果":""),Face(a),Face(b));
                }
                for(int i=0;i<3;i++)Line("育成",Catalog.Shards[i],a.N(GameData.Shards+4*i),b.N(GameData.Shards+4*i));
                Line("育成","月份",Month(a.BoardTurn),Month(b.BoardTurn));
            }
            foreach(var person in Catalog.Cards)
            {
                int o=GameData.CardFlags+person.Index-1;
                string Flags(int f)=> (f&7)==0?"未持有":string.Join(" / ",Catalog.Ranks.Where((x,j)=>(f&(1<<j))!=0));
                Line("卡片",person.Name,Flags(a.Data[o]),Flags(b.Data[o]));
            }
            for(int i=1;i<=6;i++)
            {
                var old=a.Entries(i).GroupBy(x=>x.Id).ToDictionary(x=>x.Key,x=>i==6?x.First().Quantity:x.Count());
                foreach(var items in b.Entries(i).GroupBy(x=>x.Id))
                {
                    int before=old.TryGetValue(items.Key,out var v)?v:0;
                    Line(Catalog.Slots[i],Catalog.ItemName(items.Key),before,i==6?items.First().Quantity:items.Count());
                }
            }
            return list;
        }
        internal static string Month(int v)=> "第 "+(v/12+1)+" 学年 · "+((v+3)%12+1)+" 月";
    }
}