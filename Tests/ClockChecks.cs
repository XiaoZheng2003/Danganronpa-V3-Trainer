using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using static V3Studio.GameData;
using Clock=V3Studio.GameLink.GameClock;

namespace V3Studio
{
    internal static partial class Verifier
    {
        // A self-contained model with separate presentation and logic deadlines.
        // Only the synthetic child allocates this object. The root is never a game PID.
        private sealed class TestClock : IDisposable
        {
            private readonly long root,slot,frame,table;
            private volatile bool quit;
            private Thread loop;
            private static void W(long at,long value)=>Marshal.WriteInt64(new IntPtr(at),value);
            private static long R(long at)=>Marshal.ReadInt64(new IntPtr(at));
            internal TestClock(long address)
            {
                table=Process.GetCurrentProcess().MainModule.BaseAddress.ToInt64()+GameLink.GameClock.ClockTable;
                slot=address+16;frame=address+56;root=address+0x3000;
                W(slot,root);W(root,table);W(frame,0);
                W(root+8,1);W(root+0x1DF0,1);
                Reset(0x10);Reset(0x1DF8);
            }
            private void Reset(int off)
            {
                long now=Clock.NowUs;W(root+off,now);W(root+off+8,now);
            }
            private long greatestShift;
            private bool invalid;
            private void Tick()
            {
                // The only external bits that may differ are the two start stamps.
                double leftover=0;
                const double dt=1000000.0/60;
                while(!quit)
                {
                    if(Clock.NowUs-R(root+0x10)<dt){Thread.Yield();continue;}
                    long first=R(root+0x18)-R(root+0x10);
                    Reset(0x10);
                    while(!quit && Clock.NowUs-R(root+0x1DF8)+leftover<dt)Thread.Yield();
                    long second=R(root+0x1E00)-R(root+0x1DF8);
                    long elapsed=Clock.NowUs-R(root+0x1DF8);
                    leftover=(elapsed+leftover)%dt;
                    greatestShift=Math.Max(greatestShift,Math.Max(first,second));
                    if(first<0 || second<0 || first>12500 || second>12500 || R(root+8)!=1 || R(root+0x1DF0)!=1)invalid=true;
                    Reset(0x1DF8);
                    W(frame,R(frame)+1);
                }
            }
            internal bool Control(string op)
            {
                switch(op)
                {
                    case "clock-run":
                        if(loop!=null)return false;
                        Reset(0x10);Reset(0x1DF8);
                        loop=new Thread(Tick){IsBackground=true};loop.Start();break;
                    case "clock-verify":return !invalid && greatestShift>0 && greatestShift<=12500;
                    case "clock-safe":return R(root+0x10)==R(root+0x18) && R(root+0x1DF8)==R(root+0x1E00);
                    case "clock-detach":W(slot,0);break;
                    case "clock-repair":W(slot,root);W(root,table);break;
                    case "clock-other":W(root,0);break;
                    case "clock-stop":Dispose();break;
                }
                return true;
            }
            public void Dispose(){quit=true;if(loop!=null)loop.Join();loop=null;}
        }

        private static void SpeedTest(Process child,long address,Action<string> command)
        {
            command("clock-run");
            try
            {
                using(var speed=Clock.ForFixture(child,address))
                {
                    Ok(!speed.IsRunning && speed.Target==1 && speed.Updates==0,"clock defaults");
                    Ok(speed.CanMeasure(),"timer valid");
                    Reject(()=>speed.Set(double.NaN),"NaN speed");
                    Reject(()=>speed.Set(0),"nonpositive gain");
                    Reject(()=>speed.Set(8),"unsupported speed");
                    foreach(var rate in Clock.Choices)
                        Ok(Math.Abs((1000000.0/60-Clock.Advance(rate))-1000000.0/60/rate)<0.51,"timing precision");
                    double Measure(int ms)
                    {
                        long n=speed.Counter();var timer=Stopwatch.StartNew();
                        Thread.Sleep(ms);
                        return (speed.Counter()-n)/(timer.Elapsed.TotalSeconds*60);
                    }
                    foreach(var scale in new double[]{1,1.25,1.5,2,2.5,3,4,1})
                    {
                        speed.Set(scale);
                        if(scale>1)Ok(speed.IsRunning && speed.Target==scale,"explicit enable");
                        else Ok(!speed.IsRunning && speed.Target==1,"restore");
                        Thread.Sleep(50);
                        long previous=speed.Updates;
                        double measured=Measure(600);
                        Console.WriteLine("Simulated game  target {0:0.00}x   measured {1:0.00}x   adjustments {2}",scale,measured,speed.Updates-previous);
                        Ok(measured<=scale*1.15 && measured>scale*0.72,"bounded pace");
                        Ok(scale==1?speed.Updates==previous:speed.Updates>previous,"no background writes after stop");
                        Ok(speed.LastError==null,"worker healthy");
                    }
                    command("clock-verify");command("clock-safe");
                    speed.Set(2);
                    using(var other=Clock.ForFixture(child,address))
                        Reject(()=>other.Set(2),"two windows controlling one game");
                    command("clock-detach");
                    Ok(SpinWait.SpinUntil(()=>!speed.IsRunning,2000) && speed.LastError!=null,"stop on object loss");
                    Reject(()=>speed.Set(2),"stale timer");
                    command("clock-repair");speed.Set(1.5);command("clock-other");
                    Ok(SpinWait.SpinUntil(()=>!speed.IsRunning,2000) && speed.LastError!=null,"stop on wrong object");
                    command("clock-repair");speed.Set(2);Thread.Sleep(60);speed.Dispose();
                    long count=speed.Updates;Thread.Sleep(70);
                    Ok(speed.Updates==count && !speed.IsRunning,"dispose stops updates");
                    Reject(()=>speed.Set(2),"closed clock");
                    command("clock-safe");
                }
            }
            finally{command("clock-stop");}
            Console.WriteLine("Independent frame clock checks passed.");
        }
    }
}