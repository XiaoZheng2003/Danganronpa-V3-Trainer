using System;
using Microsoft.Win32.SafeHandles;
using static V3Studio.GameData;

namespace V3Studio
{
    internal sealed partial class GameLink
    {
        // Small, read-only polling path. No inventory scan or process write
        // handle. Reject mixed frames and the instant the machine is debiting.
        internal DrawSample ReadDraw()
        {
            using(var h=Handle(pid,false))
            {
                VerifyProcess(false);
                if(OutsideBonus(h))return null;
                var owner=this;
                if(main!=0 || Pointer(h,anchor)!=block)
                {
                    bool fixture=false;
#if TESTS
                    fixture=testChild;
#endif
                    owner=new GameLink(pid,started,image,anchor,h,fixture);
                }
                owner.CheckBlock(h);
                var d=owner.LocateDraw(h);if(d==null)return null;
                byte[] raw=Read(h,d.Machine+0x44,0x188);
                var sample=DrawSample.Parse(raw,d.Machine,d.Task,d.Rpg);
                Check(sample!=null && Pointer(h,d.Manager)==d.Scene && Pointer(h,d.Scene+0x48)==d.Machine &&
                    Pointer(h,d.Machine+0x400)==d.Hud && RpgObject(h,3)==d.Wallet &&
                    Read(h,d.Machine+0x44,1)[0]==sample.Phase,DrawPending);
                if(sample.Idle || sample.Settled)
                {
                    var final=Read(h,d.Machine+0x44,0x188);
                    Check(Changes.Equal(raw,final) && IntAt(h,d.Wallet)==sample.S && IntAt(h,d.Wallet+4)==sample.U
                        && IntAt(h,d.Hud+0x154)==sample.S && IntAt(h,d.Hud+0x158)==sample.U,DrawPending);
                    bool mismatch=IntAt(h,d.Wallet+8)!=sample.G || IntAt(h,d.Hud+0x150)!=sample.G;
                    // Keep valid odds visible during a legacy wallet-only mismatch.
                    // A partially refreshed animation frame must simply be retried.
                    Check(!mismatch || (sample.Idle && d.Ready),DrawPending);
                    sample.Unsynced=mismatch;
                }
                return sample;
            }
        }
    }
}
