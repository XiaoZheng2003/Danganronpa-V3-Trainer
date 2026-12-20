using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using static V3Studio.GameData;

namespace V3Studio
{
    internal sealed partial class GameLink
    {
        // Dangan3Win build 2186010 paces both presenting and logic at 60 Hz.
        // The two timers each have a frame start followed by an untouched copy.
        // The game replaces BOTH values at the beginning of every new frame.
        internal sealed class GameClock : IDisposable
        {
            internal const int ClockRva=0x9FED38, CounterRva=0xCE80A8, ClockTable=0x772B68;
            internal const int PresentStart=0x10, LogicStart=0x1DF8;
            internal static readonly double[] Choices={1,1.25,1.5,2,2.5,3,4};
            internal static long NowUs=>(long)(Stopwatch.GetTimestamp()*(1000000.0/Stopwatch.Frequency));
            internal static long Advance(double scale)
            {
                Check(Array.IndexOf(Choices,scale)>=0,Locale.T("请选择支持的游戏倍率。"));
                return (long)Math.Round((1000000.0/60)*(1-1/scale));
            }

            private readonly int processId;
            private readonly long module,started,root,rootSlot,frameSlot;
            private readonly SafeProcessHandle reader;
            private readonly object sync=new object();
            private Thread worker;
            private volatile bool stopping;
            private volatile string failure;
            private bool closed;
            private long updates;
            private int selected;
            private volatile bool running;
            private Mutex activeOwner;
            private static string NoClock=>Locale.T("未识别此版本的游戏计时器。已停止调速，请重新连接。");
            internal int ProcessId=>processId;
            private static string OwnerName(int id)=>@"Local\V3Studio.Speed."+id;
            // Inspect only. The worker still claims the name atomically when Set starts.
            internal static bool HasController(int id)
            {
                try
                {
                    if(!Mutex.TryOpenExisting(OwnerName(id),System.Security.AccessControl.MutexRights.Synchronize,out var owner))return false;
                    owner.Dispose();return true;
                }
                catch(UnauthorizedAccessException){return true;}
                catch(WaitHandleCannotBeOpenedException){return false;}
            }
            internal bool Matches(GameLink link)=>!closed && link!=null && processId==link.pid && started==link.started && module==link.image;
            internal long EditFrame(GameLink link)
            {
                Check(Matches(link) && failure==null,Locale.T("游戏进程或计时连接已变化。"));
                long frame=Counter();
                Check(frame>=0,NoClock);
                return frame;
            }
            internal double Target=>running?Choices[selected]:1.0;
            internal bool IsRunning=>running;
            internal string LastError=>failure;
            internal long Updates=>Interlocked.Read(ref updates);
#if TESTS
            private readonly bool fixture;
#endif
            private GameClock(Process game,long clockSlot,long counterSlot)
            {
                processId=game.Id;
                started=game.StartTime.ToUniversalTime().Ticks;
                module=game.MainModule.BaseAddress.ToInt64();
                rootSlot=clockSlot;frameSlot=counterSlot;
#if TESTS
                fixture=rootSlot!=module+ClockRva;
#endif
                reader=Handle(processId,false);
                try
                {
                    root=Pointer(reader,rootSlot);
                    ValidateProcess(reader);
                    Check(Counter()>=0,NoClock);
                }
                catch{reader.Dispose();throw;}
            }
            internal static GameClock Open(GameLink bound=null)
            {
                var list=Process.GetProcessesByName("Dangan3Win");
                try
                {
                    Check(list.Length==1,list.Length==0?Locale.T("请先启动《新枪弹辩驳 V3》。"):Locale.T("请保留一个游戏进程再连接。"));
                    var p=list[0];
                    Check(bound==null || (bound.pid==p.Id && bound.started==p.StartTime.ToUniversalTime().Ticks),Locale.T("原游戏已退出，请重新连接。"));
                    VerifyExecutable(p);
                    long baseAddress=p.MainModule.BaseAddress.ToInt64();
                    return new GameClock(p,baseAddress+ClockRva,baseAddress+CounterRva);
                }
                finally{foreach(var game in list)game.Dispose();}
            }
#if TESTS
            internal static GameClock ForFixture(Process child,long slot)
            {
                Check(child.Id!=Process.GetCurrentProcess().Id && child.MainModule.FileName==Process.GetCurrentProcess().MainModule.FileName,Locale.T("仅限独立测试子进程。"));
                return new GameClock(child,slot+16,slot+56);
            }
#endif
            private void ValidateProcess(SafeProcessHandle h)
            {
                using(var target=Process.GetProcessById(processId))
                {
                    Check(target.StartTime.ToUniversalTime().Ticks==started && target.MainModule.BaseAddress.ToInt64()==module,NoClock);
#if TESTS
                    if(fixture)
                        Check(target.Id!=Process.GetCurrentProcess().Id && target.MainModule.FileName==Process.GetCurrentProcess().MainModule.FileName,NoClock);
                    else
#endif
                    {
                        Check(rootSlot==module+ClockRva && frameSlot==module+CounterRva,NoClock);
                        VerifyExecutable(target);
                        Check(Pointer(h,module+ClockTable+0x148)==module+0x49DE40,NoClock);
                    }
                }
                EnsureClock(h);
            }
            private void EnsureClock(SafeProcessHandle h)
            {
                Check(Pointer(h,rootSlot)==root && DataPage(h,root,0x1E10) && Pointer(h,root)==module+ClockTable,NoClock);
            }
            internal long Counter()
            {
                Check(!closed,Locale.T("倍速连接已断开。"));
                EnsureClock(reader);
                return Pointer(reader,frameSlot);
            }
            // Use a read-only measurement first. The GUI never enables acceleration on connect.
            internal bool CanMeasure()
            {
                EnsureClock(reader);
                long t=NowUs;
                foreach(int offset in new[]{PresentStart,LogicStart})
                {
                    var state=Read(reader,root+offset-8,24);
                    if(BitConverter.ToInt32(state,0)!=1)return false;
                    long start=BitConverter.ToInt64(state,8),refTime=BitConverter.ToInt64(state,16);
                    if(start<=0 || Math.Abs((double)t-refTime)>2000000 || start>refTime || refTime-start>13000)return false;
                }
                return true;
            }
            internal void Set(double scale)
            {
                long gain=Advance(scale);
                lock(sync)
                {
                    Check(!closed,Locale.T("倍速连接已断开。"));
                    StopCore();
                    failure=null;
                    if(gain==0)return;
                    Check(CanMeasure(),Locale.T("游戏计时暂停或刚切换场景，请在画面稳定后重试。"));
                    // Explicit enable and a confirmed post-edit resume both revalidate the same game.
                    var handle=Handle(processId,true);
                    try
                    {
                        ValidateProcess(handle);
                        activeOwner=new Mutex(false,OwnerName(processId),out bool unique);
                        Check(unique,Locale.T("同一游戏已有另一个倍速窗口。请先在原窗口恢复原速。"));
                        selected=Array.IndexOf(Choices,scale);
                        stopping=false;running=true;
                        Interlocked.Exchange(ref updates,0);
                        worker=new Thread(()=>Run(handle,gain)){IsBackground=true,Name="V3 frame pacing"};
                        worker.Start();
                    }
                    catch{activeOwner?.Dispose();activeOwner=null;handle.Dispose();worker=null;running=false;throw;}
                }
            }
            private void StopCore()
            {
                stopping=true;
                if(worker!=null){worker.Join();worker=null;}
                activeOwner?.Dispose();activeOwner=null;
                running=false;selected=0;
            }
            internal void Stop(){lock(sync)StopCore();}
            public void Dispose()
            {
                lock(sync)
                {
                    if(closed)return;
                    StopCore();closed=true;reader.Dispose();
                }
            }

            private void Run(SafeProcessHandle h,long gain)
            {
                try
                {
                    using(var timer=new LocalTick())
                    {
                        long lastLogic=0,lastPresent=0,lastFrame=Pointer(h,frameSlot),progress=NowUs;
                        while(!stopping)
                        {
                            EnsureClock(h);
                            long frame=Pointer(h,frameSlot);
                            Check(frame>=lastFrame,Locale.T("游戏计数器已重置，已停止倍速。"));
                            if(frame!=lastFrame){lastFrame=frame;progress=NowUs;}
                            Check(NowUs-progress<10000000,Locale.T("游戏已暂停超过 10 秒，倍速已关闭。"));
                            Nudge(h,PresentStart,gain,ref lastPresent);
                            Nudge(h,LogicStart,gain,ref lastLogic);
                            timer.Wait();
                        }
                    }
                }
                catch(Exception ex){if(!stopping)failure=ex.Message;}
                finally{h.Dispose();running=false;}
            }

            private void Nudge(SafeProcessHandle h,int offset,long gain,ref long last)
            {
                // Never touch a global clock, an instruction, or a timer's reference copy.
                // One bounded adjustment per observed start. A paused or old frame is skipped.
                Check(offset==PresentStart || offset==LogicStart,NoClock);
                long address=root+offset;
                byte[] pair=Read(h,address-8,24);
                long t=BitConverter.ToInt64(pair,8),reference=BitConverter.ToInt64(pair,16);
                if(t<=last || t!=reference || BitConverter.ToInt32(pair,0)!=1 || t<=gain)return;
                long age=NowUs-reference;
                if(age<0 || age>15000)return;
                byte[] value=BitConverter.GetBytes(t-gain);
                if(stopping || Pointer(h,rootSlot)!=root || Pointer(h,root)!=module+ClockTable ||
                   !Changes.Equal(pair,Read(h,address-8,24)))return;
                if(!WriteProcessMemory(h,address,value,(IntPtr)8,out var written) || (long)written!=8)
                    throw new IOException(Locale.T("游戏帧计时调整失败，已停止倍速。"));
                last=t;
                var result=Read(h,address,16);
                long actual=BitConverter.ToInt64(result,0),next=BitConverter.ToInt64(result,8);
                Check(actual==t-gain || actual>t || next>t,Locale.T("游戏帧计时回读异常，已停止倍速。"));
                Interlocked.Increment(ref updates);
            }

            // Local, waitable timer. No system-wide timer resolution changes.
            private sealed class LocalTick : IDisposable
            {
                [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
                private static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr security,string name,uint flags,uint access);
                [DllImport("kernel32.dll",SetLastError=true)]
                private static extern bool SetWaitableTimer(SafeWaitHandle handle,ref long due,int period,IntPtr callback,IntPtr arg,bool resume);
                [DllImport("kernel32.dll",SetLastError=true)]
                private static extern uint WaitForSingleObject(SafeWaitHandle handle,uint timeout);
                private readonly SafeWaitHandle tick;
                internal LocalTick()
                {
                    var timer=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x100002);
                    long delay=-10000L;
                    if(!timer.IsInvalid && SetWaitableTimer(timer,ref delay,1,IntPtr.Zero,IntPtr.Zero,false))
                        tick=timer;
                    else timer.Dispose();
                }
                internal void Wait()
                {
                    if(tick==null)Thread.Sleep(1);
                    else if(WaitForSingleObject(tick,15)==0xFFFFFFFF)throw new Win32Exception();
                }
                public void Dispose()=>tick?.Dispose();
            }
        }
    }
}