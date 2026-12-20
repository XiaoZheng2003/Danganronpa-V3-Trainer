using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32.SafeHandles;
using static V3Studio.GameData;

namespace V3Studio
{
    internal sealed partial class GameLink
    {
        // The bonus save object owns a suspended copy only. During play the active
        // SuccessMainTask owns a different Student, a separate calendar and a card pool.
        // These identities are tied to the one executable accepted by VerifyExecutable.
        internal const int TaskHostRva=0xC28060, HostTable=0x734978, BoardTable=0x740B00, StudentTable=0x741290;
        private const int ActorSize=0x1DB0, StudentObject=0x1308, StudentStats=0x1B10,
            StudentKey=0x1B70, StudentGear=0x1BA4, FragmentValue=0x1BDC;
        private static readonly byte[] ModeName=Encoding.ASCII.GetBytes("SuccessMainTask\0");

        private long TaskSlot
        {
            get
            {
#if TESTS
                if(testChild)return anchor+8;
#endif
                return image+TaskHostRva;
            }
        }

        private const int CardSize=16, DeckSize=0x4198, DefinitionStart=0x50, DefinitionSize=0x414;
        // Each card refers into this board's own definition table, not the save file.
        // The low and high words are the active and passive event identifiers.
        private static readonly int[] CardEvents={1,1,1,1,1,1,1,2,1<<16,4,5,6,7,8,2<<16,3};
        private static long Definition(long deck,int id)=>deck+DefinitionStart+id*DefinitionSize;
        private static bool ReadyDeck(SafeProcessHandle h,long deck)
        {
            if(!DataPage(h,deck,DeckSize))return false;
            byte[] table=Read(h,deck,DeckSize);
            if(BitConverter.ToInt32(table,0x4190)!=1)return false;
            for(int i=0;i<CardEvents.Length;i++)
            {
                int start=DefinitionStart+i*DefinitionSize;
                // The seven step cards share an event. The next two words choose distance and multiplier.
                int args=i<=6?i:(i==7 || i==15?0x2FFFF:0xFFFF);
                if(BitConverter.ToInt32(table,start+0x40C)!=CardEvents[i] ||
                   BitConverter.ToInt32(table,start+0x410)!=args)return false;
            }
            return true;
        }
        private static bool IsHandRecord(int offset)=>offset>=Hand && offset<HandStates && (offset-Hand)%4==0;
        private static byte[] CardRecord(GameData data,int slot)
        {
            int id=data.HandId(slot),state=data.HandState(slot),effect=data.HandEffect(slot);
            Check(data.Board!=null && ValidCard(id,state) && ValidCard(effect,state) && (state==0 || state==1),
                Locale.T("只能添加或替换可用手牌。"));
            byte[] bytes=new byte[CardSize];
            Buffer.BlockCopy(BitConverter.GetBytes(id),0,bytes,0,4);
            Buffer.BlockCopy(BitConverter.GetBytes(state),0,bytes,4,4);
            if(state==1)Buffer.BlockCopy(BitConverter.GetBytes(Definition(data.Board.Deck,effect)),0,bytes,8,8);
            return bytes;
        }
        internal sealed class BoardBinding
        {
            internal readonly long Host,Task,Actor,Deck;
            internal readonly int Id,Year;
            internal readonly long Position;
            internal readonly long[] Cards;
            internal BoardBinding(long host,long task,long actor,long deck,int id,int year,long pos,long[] cards)
            {
                Host=host;Task=task;Actor=actor;Deck=deck;Id=id;Year=year;Position=pos;Cards=cards;
            }
            internal static bool Same(BoardBinding a,BoardBinding b)
            {
                if(ReferenceEquals(a,b))return true;
                return a!=null && b!=null && a.Host==b.Host && a.Task==b.Task && a.Actor==b.Actor
                    && a.Id==b.Id && a.Year==b.Year && a.Position==b.Position && a.Deck==b.Deck && a.Cards.SequenceEqual(b.Cards);
            }

            // Logical offsets are used only by the editor. Never add board offsets
            // to the save base when writing into the running game.
            internal long Address(FieldEdit field)
            {
                int offset=field.Offset;
                if(IsHandRecord(offset))
                {
                    int slot=(offset-Hand)/4;
                    Check(field.Length==CardSize && Cards[slot]!=0,Locale.T("当前手牌无法核对。"));
                    return Cards[slot];
                }
                Check(field.Length==4,Locale.T("棋盘数据宽度不匹配。"));
                if(offset==MonthIndex)return Task+0x38;
                if(offset>=Shards && offset<Shards+12 && (offset-Shards)%4==0)
                    return Actor+FragmentValue+(offset-Shards)*2;
                if(offset>=Student && offset<Student+Stride && (offset-Student)%4==0)
                {
                    int delta=offset-Student;
                    if(delta==4 || delta==8)return Actor+StudentKey+delta;
                    if(delta>=56)return Actor+StudentStats+delta-56;
                }
                throw new InvalidDataException(Locale.T("此字段不能在当前棋盘中修改。"));
            }
        }

        private static int IntAt(SafeProcessHandle h,long address)=>BitConverter.ToInt32(Read(h,address,4),0);
        private void CheckBoard(SafeProcessHandle h,BoardBinding expected,FieldEdit field=null)
        {
            Check(expected!=null && Pointer(h,TaskSlot)==expected.Host
              && DataPage(h,expected.Host,0x40) && Pointer(h,expected.Host)==image+HostTable
              && Pointer(h,expected.Host+8)==expected.Task && DataPage(h,expected.Task,0xC0)
              && Pointer(h,expected.Task)==image+BoardTable && Pointer(h,expected.Task+0x28)==expected.Host+0x38
              && Pointer(h,expected.Task+0x90)==expected.Actor && DataPage(h,expected.Actor,ActorSize)
              && Pointer(h,expected.Actor+StudentObject)==image+StudentTable
              && IntAt(h,expected.Actor+StudentKey)==expected.Id && IntAt(h,expected.Actor+StudentKey+12)==-1
              && IntAt(h,expected.Task+0x34)==expected.Year && Pointer(h,expected.Actor+0x1D88)==expected.Position,
              Locale.T("当前棋盘或角色已经切换，请按 F5 重新读取。"));
            if(field==null || !IsHandRecord(field.Offset))return;
            string changed=Locale.T("手牌已变化，请停在掷骰菜单后按 F5 重新读取。");
            Check(Pointer(h,expected.Task+0xA0)==expected.Deck && ReadyDeck(h,expected.Deck),changed);
            var table=Read(h,expected.Deck,8*HandSlots);
            for(int i=0;i<HandSlots;i++)Check(BitConverter.ToInt64(table,i*8)==expected.Cards[i],changed);
            Check(DataPage(h,expected.Cards[(field.Offset-Hand)/4],CardSize),changed);
        }

        private BoardBinding CaptureBoard(SafeProcessHandle h,byte[] logical)
        {
            long host=Pointer(h,TaskSlot);
            if(!DataPage(h,host,0x40) || Pointer(h,host)!=image+HostTable)return null;
            long task=Pointer(h,host+8);
            if(!DataPage(h,task,0xC0) || Pointer(h,task)!=image+BoardTable ||
                !Changes.Equal(Read(h,task+8,16),ModeName) || Pointer(h,task+0x28)!=host+0x38)return null;
            long actor=Pointer(h,task+0x90),deck=Pointer(h,task+0xA0);
            if(!DataPage(h,actor,ActorSize) || Pointer(h,actor+StudentObject)!=image+StudentTable)return null;
            var now=Read(h,actor+StudentStats,ActorSize-StudentStats);
            int Value(int off)=>BitConverter.ToInt32(now,off-StudentStats);
            var calendar=Read(h,task+0x34,8);
            int year=BitConverter.ToInt32(calendar,0),month=BitConverter.ToInt32(calendar,4),id=Value(StudentKey);
            if(year<0 || year>2 || month<0 || month>11 || !Catalog.People.ContainsKey(id)
              || Value(StudentKey+4)<1 || Value(StudentKey+4)>99 || Value(StudentKey+8)<0 || Value(StudentKey+8)>2
              || Value(StudentKey+12)!=-1 || Value(StudentStats+4)<1 || Value(StudentStats+16)<1)return null;
            for(int j=0;j<3;j++)
            {
                int count=Value(FragmentValue+8*j);
                if(count<0 || count>999 || now[FragmentValue-StudentStats-4+8*j]!=j)return null;
            }
            void Put(int pos,int n)=>Buffer.BlockCopy(BitConverter.GetBytes(n),0,logical,pos,4);
            Put(BoardFlag,1);Put(YearIndex,year);Put(MonthIndex,month);
            for(int j=0;j<3;j++)Put(Shards+4*j,Value(FragmentValue+8*j));
            Buffer.BlockCopy(now,0x1D88-StudentStats,logical,BoardPosition,8);
            Buffer.BlockCopy(now,StudentKey-StudentStats,logical,Student,16);
            Buffer.BlockCopy(now,StudentGear-StudentStats,logical,Student+16,40);
            Buffer.BlockCopy(now,0,logical,Student+56,92);
            var cards=new long[HandSlots];
            bool validDeck=ReadyDeck(h,deck);
            var entries=validDeck?Read(h,deck,8*HandSlots):null;
            for(int n=0;n<HandSlots && validDeck;n++)
            {
                long entry=BitConverter.ToInt64(entries,8*n);
                // Do not treat an overlapping or aliased record as a free hand slot.
                if(!DataPage(h,entry,CardSize) || (entry<deck+DeckSize && entry+CardSize>deck)
                    || (entry<actor+ActorSize && entry+CardSize>actor) || (entry<task+0xC0 && entry+CardSize>task)
                    || (entry<block+Length+HeaderSize && entry+CardSize>block)
                    || cards.Take(n).Any(old=>Math.Abs(old-entry)<CardSize)){validDeck=false;break;}
                var bytes=Read(h,entry,CardSize);
                int card=BitConverter.ToInt32(bytes,0),state=BitConverter.ToInt32(bytes,4);
                // v1.4 could leave the old definition attached to a changed ID. Only an
                // exact match to another entry in *this* table is eligible for explicit repair.
                long pointer=BitConverter.ToInt64(bytes,8);
                int effect=-1;
                if(pointer!=0)
                {
                    for(int i=0;i<CardEvents.Length;i++)
                        if(pointer==Definition(deck,i)){effect=i;break;}
                    if(effect<0){validDeck=false;break;}
                }
                if(!ValidCard(card,state) || !ValidCard(effect,state) || (state!=1 && card!=effect))
                {validDeck=false;break;}
                cards[n]=entry;
                Put(Hand+4*n,card);Put(HandStates+4*n,state);Put(LiveEffects+4*n,effect);
            }
            // Leave the rest of the board readable when the game is sorting or using a card.
            if(!validDeck || !Changes.Equal(entries,Read(h,deck,8*HandSlots)))
            {
                Array.Clear(cards,0,HandSlots);
                Array.Clear(logical,Hand,LiveHandEnd-Hand);
                Put(HandStates,-1);
            }
            var map=new BoardBinding(host,task,actor,deck,id,year,BitConverter.ToInt64(logical,BoardPosition),cards);
            CheckBoard(h,map);
            return map;
        }

        private static bool InBoard(int pos)=>pos>=BoardFlag && pos<BoardFlag+0x1000;
    }
}