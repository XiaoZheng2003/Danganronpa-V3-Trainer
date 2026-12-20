using System;
using Microsoft.Win32.SafeHandles;
using static V3Studio.GameData;

namespace V3Studio
{
    internal sealed partial class GameLink
    {
        // The RPG and Development menus use different scene wrappers. Both
        // present the same machine, with a spending balance and a separate HUD.
        internal const int RpgCardScene=0x727BD8, SuccessCardScene=0x736390,
            CardMachine=0x71CAB8, CardMenu=0x71E168, CardFont=0x71E138;
        private static string DrawPending=>Locale.T("正在切换抽卡界面，暂时无法核对余额。请停在抽卡选择菜单。");
        private static string DrawChanged=>Locale.T("抽卡界面或余额已变化。请回到选择抽卡次数的菜单，按 F5 重新读取。");
        private static bool DrawMoney(int field)=>field==Gold || field==LiveWallet || field==LiveDisplay;

        internal sealed class GachaBinding
        {
            internal readonly bool Rpg,Ready;
            internal readonly DrawOdds Odds;
            internal readonly long Host,Task,Manager,Scene,Machine,Hud,Wallet;
            internal GachaBinding(bool rpg,bool ready,long host,long task,long manager,long scene,long machine,long hud,long wallet,DrawOdds odds)
            {
                Odds=odds;Rpg=rpg;Ready=ready;Host=host;Task=task;Manager=manager;Scene=scene;Machine=machine;Hud=hud;Wallet=wallet;
            }
            internal static bool Same(GachaBinding a,GachaBinding b)
            {
                if(ReferenceEquals(a,b))return true;
                return a!=null && b!=null && a.Rpg==b.Rpg && a.Ready==b.Ready && a.Host==b.Host && a.Task==b.Task
                    && a.Manager==b.Manager && a.Scene==b.Scene && a.Machine==b.Machine && a.Hud==b.Hud && a.Wallet==b.Wallet && DrawOdds.Same(a.Odds,b.Odds);
            }
            internal long Address(FieldEdit field)
            {
                Check(Ready && field.Length==4 && DrawMoney(field.Offset),DrawChanged);
                if(field.Offset==Gold)return Machine+0x50;
                if(field.Offset==LiveWallet)return Wallet+8;
                return Hud+0x150;
            }
        }

        private GachaBinding LocateDraw(SafeProcessHandle h)
        {
            long host=RpgObject(h,0);
            bool rpg=host!=0;
            if(!rpg)host=Pointer(h,TaskSlot);
            if(!DataPage(h,host,0x40) || Pointer(h,host)!=image+HostTable)return null;
            long task=Pointer(h,host+8);
            if(!DataPage(h,task,rpg?0x50:0xC0) || Pointer(h,task)!=image+(rpg?RpgTaskTable:BoardTable))return null;
            long manager=Pointer(h,task+(rpg?0x38:0xB8));
            if(manager==0)return null;
            Check(DataPage(h,manager,16),DrawPending);
            // The second entry may still refer to the machine after leaving it.
            long scene=Pointer(h,manager);
            if(scene==0)return null;
            Check(DataPage(h,scene,8),DrawPending);
            if(Pointer(h,scene)!=image+(rpg?RpgCardScene:SuccessCardScene))return null;
            var name=rpg?RpgName:ModeName;
            Check(Pointer(h,task+0x28)==host+0x38 && Changes.Equal(Read(h,task+8,name.Length),name) &&
                DataPage(h,scene,0x50) && Pointer(h,scene+0x38)==manager && Pointer(h,scene+0x40)==task,DrawPending);
            long machine=Pointer(h,scene+0x48),wallet=RpgObject(h,3);
            Check(DataPage(h,machine,0x490) && Pointer(h,machine)==image+CardMachine && DataPage(h,wallet,32),DrawPending);
            long hud=Pointer(h,machine+0x400);
            Check(DataPage(h,hud,0x168) && Pointer(h,hud)==image+CardMenu && Pointer(h,hud+0x118)==image+CardFont,DrawPending);
            bool Separate(long a,int size,long b,int length)=>a+size<=b || b+length<=a;
            Check(Separate(machine,0x490,hud,0x168) && Separate(machine,0x490,wallet,32) && Separate(hud,0x168,wallet,32)
                && Separate(block,Length+HeaderSize,wallet,32) && Separate(block,Length+HeaderSize,machine,0x490)
                && Separate(block,Length+HeaderSize,hud,0x168),DrawPending);
            // Only the idle machine selector accepts a new purchase. Confirmation,
            // debit, draw animation and the automatic save are read-only.
            bool ready=Read(h,task+(rpg?0x30:0x60),1)[0]==4 && Read(h,machine+0x44,1)[0]==4
                && IntAt(h,machine+0x450)==0 && Read(h,machine+0x454,1)[0]==0 && Pointer(h,hud+0x130)!=0;
            var odds=DrawOdds.Read(Read(h,machine+0x5C,28),0);
            return new GachaBinding(rpg,ready,host,task,manager,scene,machine,hud,wallet,odds);
        }

        private void CaptureDraw(SafeProcessHandle h,byte[] data,GachaBinding draw,DungeonBinding dungeon)
        {
            if(draw==null)return;
            Check(draw.Rpg==(dungeon!=null) && (dungeon==null || draw.Wallet==dungeon.Wallet),DrawChanged);
            var cash=Read(h,draw.Wallet,12);
            var available=Read(h,draw.Machine+0x50,12);
            var display=Read(h,draw.Hud+0x150,12);
            // The two ticket counters identify the same machine. Never edit them.
            for(int k=0;k<2;k++)Check(BitConverter.ToInt32(cash,k*4)==BitConverter.ToInt32(available,4+k*4)
                && BitConverter.ToInt32(available,4+k*4)==BitConverter.ToInt32(display,4+k*4),DrawPending);
            Buffer.BlockCopy(available,0,data,Gold,4);
            Buffer.BlockCopy(cash,8,data,LiveWallet,4);
            Buffer.BlockCopy(display,0,data,LiveDisplay,4);
            Check(GachaBinding.Same(draw,LocateDraw(h)) && IntAt(h,draw.Wallet+8)==BitConverter.ToInt32(cash,8)
                && IntAt(h,draw.Machine+0x50)==BitConverter.ToInt32(available,0)
                && IntAt(h,draw.Hud+0x150)==BitConverter.ToInt32(display,0),DrawChanged);
        }
    }
}
