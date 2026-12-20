using System;
using System.Linq;
using Microsoft.Win32.SafeHandles;
using static V3Studio.GameData;

namespace V3Studio
{
    internal sealed partial class GameLink
    {
        // The active object begins with private game state. Its payload at +20
        // corresponds to save +598. Neither the slot label nor the two save
        // buffers farther down the allocation are live edit targets.
        internal const int StoryPointer=0xD20080,StoryScript=0xC28088,ScriptTable=0x772180,StoryBias=0x578;
        private static string StoryChanged=>Locale.T("本篇或红鲑鱼场景已经切换。请停在手册菜单，按 F5 重新读取。");
        private readonly long main,script;
        private readonly int scene,protagonist;
        private long StoryRoot(SafeProcessHandle h,bool reader)
        {
#if TESTS
            if(testChild)return Pointer(h,anchor+(reader?112:104));
#endif
            return Pointer(h,image+(reader?StoryScript:StoryPointer));
        }
        private bool OutsideBonus(SafeProcessHandle h)=>RpgObject(h,0)==0 && Pointer(h,TaskSlot)==0;
        private bool MainObject(SafeProcessHandle h,long data,long player)
        {
            if(!DataPage(h,data,0xAFBC) || !DataPage(h,player,16) || Pointer(h,player)!=image+ScriptTable
                || IntAt(h,data+0x20)!=7 || Pointer(h,data+0x28)<=0)return false;
            int hero=BitConverter.ToUInt16(Read(h,data+Hero-StoryBias,2),0);
            return hero==0 || hero==15;
        }
        private void CheckMain(SafeProcessHandle h)
        {
            Check(OutsideBonus(h) && StoryRoot(h,false)==main && StoryRoot(h,true)==script && MainObject(h,main,script)
                && IntAt(h,main+0x2630)==scene && IntAt(h,main+0x2408)==protagonist,StoryChanged);
        }
        private GameData CaptureMain(SafeProcessHandle h,long address)
        {
            var raw=new byte[FileSize];
            void Copy(int offset,int length)=>Buffer.BlockCopy(Read(h,address+offset-StoryBias,length),0,raw,offset,length);
            Copy(StoryVersion,4);Copy(Logic,4);Copy(Hero,0x16);Copy(Mono,2);
            Copy(GiftOrder,GiftMissing+32-GiftOrder);Copy(KaedeBond,Love+64-KaedeBond);
            Copy(Casino,4);Copy(EquippedTrial,16);
            var state=new GameData(raw,true,null,null,liveSession);
            Check(state.HasStory,StoryChanged);
            return state;
        }
        private long MainAddress(FieldEdit field,GameData data)
        {
            int at=field.Offset;
            Check(data.HasStory && !data.Ready && ReferenceEquals(data.LiveSession,liveSession)
                && Changes.StoryRegions.Any(r=>at>=r.Item1 && at+field.Length<=r.Item1+r.Item2 &&
                    field.Length==r.Item3 && (at-r.Item1)%r.Item3==0),StoryChanged);
            return main+at-StoryBias;
        }
#if TESTS
        internal GameData ReadMainOnly()
        {
            using(var h=Handle(pid,false))
            {
                VerifyProcess(false);
                long address=StoryRoot(h,false),controller=StoryRoot(h,true);
                Check(MainObject(h,address,controller),StoryChanged);
                // Do not return a writable-session token from the diagnostic view.
                var a=CaptureMain(h,address);
                Check(StoryRoot(h,false)==address && StoryRoot(h,true)==controller,StoryChanged);
                return new GameData(a.Data,true);
            }
        }
#endif
    }
}
