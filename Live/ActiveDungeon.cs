using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32.SafeHandles;
using static V3Studio.GameData;

namespace V3Studio
{
    internal sealed partial class GameLink
    {
        // The checkpoint under AnchorRva can lag by several floors. Use the RPG
        // party controller, current student objects and their shared inventory.
        internal const int RpgTaskTable=0x725C98, UnitTable=0x726470, HeroTable=0x7235E8,
            InventoryTable=0x7238A8, PocketTable=0x723AC0, MaterialTable=0x723AF8, GearTable=0x7232B0;
        internal const int UnitSize=0xF8, HeroSize=0x8D0, StatsAt=0x808, KeyAt=0x868,
            GearAt=0x89C, OwnerAt=0x8C8, PocketSize=0x30;
        private static string RpgPending=>Locale.T("迷宫正在载入队伍或物品。请等迷宫菜单稳定，工坊会重新核对出战记录。");
        private static string RpgChanged=>Locale.T("迷宫场景、队员或物品已经切换，请在静止菜单按 F5 重新读取。");
        private static readonly byte[] RpgName=Encoding.ASCII.GetBytes("RpgMainTask\0");
        private static readonly int[] RpgGlobals={0xC28038,0xA1E148,0xA20378,0xA20348,0xA1E0D8};
        private long RpgObject(SafeProcessHandle h,int key)
        {
#if TESTS
            if(testChild)return Pointer(h,anchor+64+8*key);
#endif
            return Pointer(h,image+RpgGlobals[key]);
        }
        internal sealed class DungeonBinding
        {
            internal readonly long Host,Task,Party,Units,Register,Wallet,Inventory,Serial;
            internal readonly long[] Actors=new long[4],Pockets=new long[7];
            internal readonly int[] Ids=new int[4],Slots=new int[4],Counts=new int[7];
            internal readonly List<long> Materials=new List<long>();
            internal readonly List<long> Items=new List<long>();
            internal readonly List<int> MaterialIds=new List<int>(),MaterialSerials=new List<int>();
            internal DungeonBinding(long host,long task,long party,long units,long register,long wallet,long inventory,long serial)
            {
                Host=host;Task=task;Party=party;Units=units;Register=register;Wallet=wallet;Inventory=inventory;Serial=serial;
            }
            internal bool SameMember(DungeonBinding next,int pos)
            {
                int n=(pos-Team)/Stride;
                return next!=null && n>=0 && n<4 && Host==next.Host && Task==next.Task && Party==next.Party
                    && Units==next.Units && Actors[n]!=0 && Actors[n]==next.Actors[n] && Ids[n]==next.Ids[n] && Slots[n]==next.Slots[n];
            }
            internal static bool Same(DungeonBinding a,DungeonBinding b)
            {
                if(ReferenceEquals(a,b))return true;
                return a!=null && b!=null && a.Host==b.Host && a.Task==b.Task && a.Party==b.Party &&
                  a.Units==b.Units && a.Register==b.Register && a.Wallet==b.Wallet && a.Inventory==b.Inventory &&
                  a.Serial==b.Serial && a.Actors.SequenceEqual(b.Actors) && a.Ids.SequenceEqual(b.Ids) && a.Slots.SequenceEqual(b.Slots) &&
                  a.Pockets.SequenceEqual(b.Pockets) && a.Counts.SequenceEqual(b.Counts) && a.Items.SequenceEqual(b.Items);
            }
            internal static bool Owns(int off)=>off==Gold || (off>=Roster && off<CardFlags)
                || (off>=Bag && off<BagEnd) || (off>=Team && off<TeamEnd);

            // No logical unit field is ever translated to an offset in the checkpoint.
            internal long Address(FieldEdit f)
            {
                int off=f.Offset;
                Check(f.Length==4 && (off&3)==0,Locale.T("迷宫字段长度不正确。"));
                if(off==Gold)return Wallet+8;
                if(off>=MaterialBag && off<BagEnd)
                {
                    int d=off-MaterialBag-20;
                    Check(d>=0 && d%20==0 && d/20<Materials.Count,Locale.T("该素材已不在当前仓库中。"));
                    return Materials[d/20]+24;
                }
                bool deployed=off>=Team && off<TeamEnd;
                Check(deployed || (off>=Roster+Stride*3 && off<Roster+Stride*162),Locale.T("无效的角色记录。"));
                int index=(off-(deployed?Team:Roster))/Stride,delta=(off-(deployed?Team:Roster))%Stride;
                long hero=deployed?Actors[index]:Register+index*HeroSize;
                Check(hero!=0 && (!deployed || Ids[index]!=0),Locale.T("出战栏位已空。"));
                if(delta==4 || delta==8)return hero+KeyAt+delta;
                if(delta>=56 && delta<=144)return hero+StatsAt+delta-56;
                throw new InvalidDataException(Locale.T("无法在实时迷宫中修改此字段。"));
            }
        }
        private bool DungeonScene(SafeProcessHandle h,long host,long task)
        {
            return DataPage(h,host,0x40) && Pointer(h,host)==image+HostTable && Pointer(h,host+8)==task
                && DataPage(h,task,0x50) && Pointer(h,task)==image+RpgTaskTable
                && Changes.Equal(Read(h,task+8,RpgName.Length),RpgName) && Pointer(h,task+0x28)==host+0x38;
        }
        private void CheckDungeon(SafeProcessHandle h,DungeonBinding d,FieldEdit field=null)
        {
            long host=RpgObject(h,0);
            if(d==null){Check(host==0,RpgChanged);return;}
            Check(host==d.Host && DungeonScene(h,host,d.Task)
                && RpgObject(h,1)==d.Party && RpgObject(h,2)==d.Register && RpgObject(h,3)==d.Wallet
                && RpgObject(h,4)==d.Serial && DataPage(h,d.Party,48) && Pointer(h,d.Party)==d.Units
                && DataPage(h,d.Units-8,4*UnitSize+8) && Pointer(h,d.Units-8)==4
                && DataPage(h,d.Wallet,24) && DataPage(h,d.Serial,4) && DataPage(h,d.Register,162*HeroSize)
                && Pointer(h,d.Party+40)==d.Inventory && DataPage(h,d.Inventory,8+7*PocketSize)
                && Pointer(h,d.Inventory)==image+InventoryTable,RpgChanged);
            var units=Read(h,d.Units,4*UnitSize);
            for(int n=0;n<4;n++)
            {
                long p=d.Actors[n];
                Check(BitConverter.ToInt64(units,n*UnitSize)==image+UnitTable &&
                    BitConverter.ToInt64(units,n*UnitSize+8)==p,RpgChanged);
                if(p==0)continue;
                Check(DataPage(h,p,HeroSize) && Pointer(h,p)==image+HeroTable && Pointer(h,p+OwnerAt)==d.Inventory
                    && IntAt(h,p+KeyAt)==d.Ids[n] && IntAt(h,p+KeyAt+12)==d.Slots[n],RpgChanged);
            }
            if(field==null)return;
            int off=field.Offset;
            if(off>=Roster && off<CardFlags)
            {
                int k=(off-Roster)/Stride;
                long p=d.Register+k*HeroSize;
                Check(Pointer(h,p)==image+HeroTable && Pointer(h,p+OwnerAt)==d.Inventory &&
                    Catalog.People.TryGetValue(IntAt(h,p+KeyAt),out var person) &&
                    person.Index==k/3 && IntAt(h,p+KeyAt+12)==k%3,RpgChanged);
            }
            if(off>=MaterialBag && off<BagEnd)
            {
                int index=(off-MaterialBag-20)/20;
                long pocket=d.Inventory+8+6*PocketSize;
                long row=d.Materials[index];
                Check(Pointer(h,pocket)==image+PocketTable && Pointer(h,pocket+8)==d.Pockets[6]
                    && IntAt(h,pocket+36)==d.Counts[6] && DataPage(h,d.Pockets[6],d.Counts[6]*8)
                    && Pointer(h,d.Pockets[6]+8*index)==row && DataPage(h,row,28) && Pointer(h,row)==image+MaterialTable
                    && IntAt(h,row+8)==d.MaterialIds[index] && IntAt(h,row+12)==6 && IntAt(h,row+16)==d.MaterialSerials[index],RpgChanged);
            }
        }
        private DungeonBinding CaptureDungeon(SafeProcessHandle h,byte[] data)
        {
            long host=RpgObject(h,0);
            if(host==0)return null;
            Check(DataPage(h,host,0x40),RpgPending);
            long task=Pointer(h,host+8),party=RpgObject(h,1),register=RpgObject(h,2),wallet=RpgObject(h,3),serial=RpgObject(h,4);
            Check(DungeonScene(h,host,task) && DataPage(h,party,48) && DataPage(h,register,162*HeroSize)
                && DataPage(h,wallet,24) && DataPage(h,serial,4),RpgPending);
            long units=Pointer(h,party),inventory=Pointer(h,party+40);
            Check(DataPage(h,units-8,UnitSize*4+8) && Pointer(h,units-8)==4
                && DataPage(h,inventory,8+7*PocketSize) && Pointer(h,inventory)==image+InventoryTable,RpgPending);
            var d=new DungeonBinding(host,task,party,units,register,wallet,inventory,serial);
            var money=Read(h,wallet,24);
            Buffer.BlockCopy(money,8,data,Gold,4);
            Buffer.BlockCopy(money,20,data,FloorRecord,4);
            Buffer.BlockCopy(Read(h,serial,4),0,data,NextItem,4);
            void CopyHero(byte[] raw,int start,int pos)
            {
                Check(BitConverter.ToInt64(raw,start)==image+HeroTable && BitConverter.ToInt64(raw,start+OwnerAt)==inventory,RpgPending);
                Buffer.BlockCopy(raw,start+KeyAt,data,pos,16);
                Buffer.BlockCopy(raw,start+GearAt,data,pos+16,40);
                Buffer.BlockCopy(raw,start+StatsAt,data,pos+56,92);
            }
            var graduates=Read(h,register,162*HeroSize);
            for(int n=0;n<162;n++)CopyHero(graduates,n*HeroSize,Roster+n*Stride);
            var unitData=Read(h,units,4*UnitSize);
            var deployed=new HashSet<long>();
            for(int n=0;n<4;n++)
            {
                long p=d.Actors[n]=BitConverter.ToInt64(unitData,UnitSize*n+8);
                if(p==0)continue;
                Check(DataPage(h,p,HeroSize) && deployed.Add(p) && (p+HeroSize<=register || p>=register+162*HeroSize),RpgPending);
                var hero=Read(h,p,HeroSize);
                d.Ids[n]=BitConverter.ToInt32(hero,KeyAt);
                d.Slots[n]=BitConverter.ToInt32(hero,KeyAt+12);
                if(d.Ids[n]==0)continue;
                CopyHero(hero,0,Team+n*Stride);
            }
            CaptureItems(h,d,data);
            CheckDungeon(h,d);
            return d;
        }
        private void CaptureItems(SafeProcessHandle h,DungeonBinding d,byte[] data)
        {
            // The checkpoint and live bags differ both in layout and in item order.
            void Set(int off,int v)=>Buffer.BlockCopy(BitConverter.GetBytes(v),0,data,off,4);
            var pockets=Read(h,d.Inventory+8,PocketSize*7);
            var ids=new HashSet<int>();
            var serials=new HashSet<int>();
            Array.Clear(data,Bag,BagEnd-Bag);
            for(int k=0;k<7;k++)
            {
                int offset=k*PocketSize,p=Bag+k*BagSize;
                int count=d.Counts[k]=BitConverter.ToInt32(pockets,offset+36);
                long start=d.Pockets[k]=BitConverter.ToInt64(pockets,offset+8);
                Check(BitConverter.ToInt64(pockets,offset)==image+PocketTable && BitConverter.ToInt32(pockets,offset+32)==300
                    && count>=0 && count<=300 && BitConverter.ToInt64(pockets,offset+16)==start+count*8
                    && BitConverter.ToInt64(pockets,offset+24)==start+300*8 && DataPage(h,start,300*8),RpgPending);
                Set(p,300);Set(p+4,count);
                if(count==0)continue;
                byte[] list=Read(h,start,count*8);
                for(int j=0;j<count;j++)
                {
                    int row=p+8+20*j;
                    long entry=BitConverter.ToInt64(list,j*8);
                    d.Items.Add(entry);
                    bool mat=k==6;
                    int length=mat?28:100;
                    Check(DataPage(h,entry,length),RpgPending);
                    var item=Read(h,entry,length);
                    int Val(int o)=>BitConverter.ToInt32(item,o);
                    int id=Val(8),serial=Val(16);
                    Check(BitConverter.ToInt64(item,0)==image+(mat?MaterialTable:GearTable) && Val(12)==k &&
                        serial>=0 && serials.Add(serial) && Catalog.Items.TryGetValue(id,out var known) && known.Kind==k,RpgPending);
                    Set(row,id);Set(row+4,serial);Set(row+8,mat?0:1);
                    Set(row+12,Val(mat?24:92));Set(row+16,mat?0:Val(96));
                    if(mat)
                    {
                        Check(ids.Add(id),RpgPending);
                        d.Materials.Add(entry);d.MaterialIds.Add(id);d.MaterialSerials.Add(serial);
                    }
                }
                Check(Changes.Equal(Read(h,start,count*8),list),RpgChanged);
            }
            Check(Changes.Equal(Read(h,d.Inventory+8,PocketSize*7),pockets),RpgChanged);
        }
    }
}
