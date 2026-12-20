using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;
using static V3Studio.GameData;

namespace V3Studio
{
    // Windows x64. Only the data object owned by the active bonus mode is used.
    // Copies made by Steam, the load screen and the main story are never targets.
    internal sealed partial class GameLink
    {
        internal const string SupportedHash = "503073A67A2CC0056B7D11D400FB9736C65EEC46EC6877478E6FF1CCB6526438";
        internal const int AnchorRva = 0xA20390, Origin = 0xB534, Length = 0x25000;
        private const int HeaderSize=0x18;
        private const uint ReadAccess=0x400|0x10, WriteAccess=ReadAccess|0x20|0x8;
        private const string Changed="游戏数据已变化。请停在静止菜单，重新读取后再操作。";
        private const string NotReady="游戏正在载入或切换模式，暂时无法核对数据。请停在育成棋盘或迷宫菜单后重试。";
        private const string Replaced="游戏已重新载入数据，原来的连接已过期。请按 F5 重新读取。";
        private readonly byte[] managers;
        private readonly object liveSession=new object();
        private readonly int pid;
        private readonly long started, image, anchor, block;
        private GameData lastBefore,lastAfter;
        internal bool CanRevert=>lastBefore!=null && lastAfter!=null;
        internal void ForgetRevert()=>lastBefore=lastAfter=null;
        internal int ProcessId=>pid;
        internal DateTime ReadAt { get; private set; }
        private GameLink(int id,long ticks,long module,long slot,SafeProcessHandle h)
        {
            pid=id;started=ticks;image=module;anchor=slot;
            block=Pointer(h,anchor);
            Check(DataPage(h,block,Length+HeaderSize),NotReady);
            managers=Read(h,block+Length,HeaderSize);
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Page
        {
            public long Address, Allocation;
            public uint AllocationProtect, Pad1;
            public long Size;
            public uint State, Protect, Type, Pad2;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern SafeProcessHandle OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern bool ReadProcessMemory(SafeProcessHandle h,long address,[Out]byte[] data,IntPtr size,out IntPtr got);
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern bool WriteProcessMemory(SafeProcessHandle h,long address,byte[] data,IntPtr size,out IntPtr written);
        [DllImport("kernel32.dll",SetLastError=true)]
        private static extern IntPtr VirtualQueryEx(SafeProcessHandle h,long address,out Page page,IntPtr length);

        private static SafeProcessHandle Handle(int pid,bool write)
        {
            var h=OpenProcess(write?WriteAccess:ReadAccess,false,pid);
            if(h.IsInvalid)
            {
                int code=Marshal.GetLastWin32Error();
                h.Dispose();throw new IOException("无法访问游戏。请确认游戏正在运行，且与修改器的权限等级相同。系统错误 "+code);
            }
            return h;
        }
        private static byte[] Read(SafeProcessHandle h,long at,int size)
        {
            var bytes=new byte[size];
            if(!ReadProcessMemory(h,at,bytes,(IntPtr)size,out var got) || (int)got!=size)
                throw new IOException("不能完整读取游戏数据。请确认游戏仍在运行，重新连接。");
            return bytes;
        }
        private static long Pointer(SafeProcessHandle h,long at)=>BitConverter.ToInt64(Read(h,at,8),0);
        private static bool DataPage(SafeProcessHandle h,long at,int size)
        {
            if(at<0x10000 || at>0x7ffffffe0000L-size || at%8!=0)return false;
            if(VirtualQueryEx(h,at,out var m,(IntPtr)Marshal.SizeOf(typeof(Page)))==IntPtr.Zero)return false;
            return m.State==0x1000 && m.Protect==4 && m.Type==0x20000 && at>=m.Address && at+size<=m.Address+m.Size;
        }
        private void CheckBlock(SafeProcessHandle h)
        {
            Check(Pointer(h,anchor)==block,Replaced);
            Check(DataPage(h,block,Length+HeaderSize),NotReady);
            // Three independent helper objects must point back into their own segment.
            byte[] links=Read(h,block+Length,HeaderSize);
            Check(Changes.Equal(links,managers),Replaced);
            for(int j=0;j<3;j++)
            {
                long manager=BitConverter.ToInt64(links,j*8);
                int relative=j==0 ? 0 : j==1 ? 0x20000 : 0x21000;
                Check(DataPage(h,manager,8) && Pointer(h,manager)==block+relative,NotReady);
            }
        }
        private static void VerifyExecutable(Process process)
        {
            var mod=process.MainModule;
            Check(process.ProcessName.Equals("Dangan3Win",StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(mod.FileName).Equals("Dangan3Win.exe",StringComparison.OrdinalIgnoreCase)
                && mod.ModuleMemorySize>AnchorRva+8,"不是兼容的 Dangan3Win.exe 进程。");
            string value;
            using(var file=File.OpenRead(mod.FileName))
            using(var sha=SHA256.Create())value=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
            Check(value==SupportedHash,"游戏版本不匹配，实时连接已停用。当前仅支持已核对的 Steam 版 2186010，仍可使用兼容的离线存档。");
        }
        internal static GameLink Connect()
        {
            Check(IntPtr.Size==8,"实时模式需要 64 位系统。");
            var games=Process.GetProcessesByName("Dangan3Win");
            try
            {
                Check(games.Length==1,games.Length==0?"请先启动游戏，读档并进入培育计划或绝望迷宫。":"检测到多个游戏进程，请只保留一个实例。");
                var game=games[0];
                using(var h=Handle(game.Id,false))
                {
                    VerifyExecutable(game);
                    long module=game.MainModule.BaseAddress.ToInt64(),slot=module+AnchorRva;
                    var link=new GameLink(game.Id,game.StartTime.ToUniversalTime().Ticks,module,slot,h);
                    link.CheckBlock(h);
                    return link;
                }
            }
            finally{foreach(var p in games)p.Dispose();}
        }
        private void VerifyProcess(bool write)
        {
            using(var process=Process.GetProcessById(pid))
            {
                Check(process.StartTime.ToUniversalTime().Ticks==started && process.MainModule.BaseAddress.ToInt64()==image,
                    "原来的游戏进程已退出，请断开再连接。");
#if TESTS
                if(testChild)Check(process.MainModule.FileName==Process.GetCurrentProcess().MainModule.FileName && pid!=Process.GetCurrentProcess().Id,"非法测试目标。");
                else
#endif
                {
                    Check(process.ProcessName.Equals("Dangan3Win",StringComparison.OrdinalIgnoreCase) && anchor==image+AnchorRva,"游戏进程已变化。");
                    if(write)VerifyExecutable(process);
                }
            }
        }
        internal sealed class Reading
        {
            internal readonly GameLink Link;
            internal readonly GameData Data;
            internal Reading(GameLink link,GameData data){Link=link;Data=data;}
        }
        // Only the read path may follow the active slot to a replacement object.
        // A replacement cannot inherit the previous session's draft or undo target.
        internal Reading ReadLatest(bool reset=false)
        {
            using(var h=Handle(pid,false))
            {
                VerifyProcess(false);
                var candidate=new GameLink(pid,started,image,anchor,h);
#if TESTS
                candidate.testChild=testChild;
#endif
                var link=!reset && block==candidate.block && Changes.Equal(managers,candidate.managers)?this:candidate;
                return new Reading(link,link.Capture(h));
            }
        }
        internal bool GameStillRunning()
        {
            try{using(var p=Process.GetProcessById(pid))return !p.HasExited && p.StartTime.ToUniversalTime().Ticks==started;}
            catch(Exception){return false;}
        }
        private GameData Capture(SafeProcessHandle h)
        {
            CheckBlock(h);
            var data=new byte[FileSize];
            Buffer.BlockCopy(Read(h,block,Length),0,data,Origin,Length);
            CheckBlock(h);
            // Don't surface a stale suspended game in a live session.
            Array.Clear(data,BoardFlag,0x1000);
            // The team in the shared block is only a checkpoint, even when it
            // looks valid. Expose deployed members only through the actual RPG.
            Array.Clear(data,Team,TeamEnd-Team);
            var board=CaptureBoard(h,data);
            var dungeon=CaptureDungeon(h,data);
            Check(board==null || dungeon==null,NotReady);
            CheckBlock(h);
            var result=new GameData(data,true,board,dungeon,liveSession);
            result.Validate();
            return result;
        }
        internal GameData ReadCurrent()
        {
            using(var h=Handle(pid,false))
            {
                VerifyProcess(false);
                return Capture(h);
            }
        }
        internal void MarkRead()=>ReadAt=DateTime.Now;
        internal GameData Snapshot()
        {
            var snap=ReadCurrent();ReadAt=DateTime.Now;return snap;
        }
        internal static bool Equivalent(GameData a,GameData b)
        {
            if(a==null||b==null||!a.Live||!b.Live)return false;
            try{VerifyStable(a,b);return true;}
            catch(InvalidDataException){return false;}
        }
#if TESTS
        private bool testChild;
        internal int SimulatedFailureAfter=-1;
        internal static GameLink ForTestChild(Process child,long slot)
        {
            Check(child.Id!=Process.GetCurrentProcess().Id && child.MainModule.FileName==Process.GetCurrentProcess().MainModule.FileName,"测试仅限独立测试子进程。");
            using(var h=Handle(child.Id,false))
                return new GameLink(child.Id,child.StartTime.ToUniversalTime().Ticks,child.MainModule.BaseAddress.ToInt64(),slot,h){testChild=true};
        }
#endif
        // The on-disk ID and state are separate fields. In memory they belong to
        // one record with a board-local definition. Keep it together for undo too.
        private static IEnumerable<FieldEdit> LiveRecords(GameData before,GameData after,IEnumerable<FieldEdit> logical)
        {
            var seen=new bool[HandSlots];
            foreach(var f in logical)
            {
                if(f.Offset<Hand || f.Offset>=LiveHandEnd){yield return f;continue;}
                int slot=((f.Offset-Hand)/4)%HandSlots;
                if(seen[slot])continue;
                seen[slot]=true;
                yield return new FieldEdit(Hand+4*slot,CardRecord(before,slot),CardRecord(after,slot));
            }
        }
        // All addresses and field lengths are derived here. Callers only supply typed snapshots.
        private long AddressOf(FieldEdit f, GameData data)
        {
            var board=data.Board;
            Check((f.Length==1 || f.Length==4 || (IsHandRecord(f.Offset) && f.Length==CardSize)) &&
                f.Offset>=Gold && f.Offset+f.Length<=TeamEnd &&
                f.Offset+f.Length<=Origin+Length,"字段不在允许范围。");
            if(InBoard(f.Offset))
            {
                Check(board!=null,"没有可操作的实时棋盘，请重新读取。");
                return board.Address(f);
            }
            if(data.InDungeon && DungeonBinding.Owns(f.Offset))return data.Dungeon.Address(f);
            Check(f.Offset<Team,"未连接当前迷宫队伍，已停止写入。");
            return block+(f.Offset-Origin);
        }
        private void CheckTarget(SafeProcessHandle h,GameData data,FieldEdit field)
        {
            CheckBlock(h);
            CheckDungeon(h,data.Dungeon,field);
            if(InBoard(field.Offset))CheckBoard(h,data.Board,field);
        }
        private void Store(SafeProcessHandle h,FieldEdit field,byte[] bytes,GameData data)
        {
            CheckTarget(h,data,field);
            long pos=AddressOf(field,data);
            Check(bytes.Length==field.Length,"写入长度无效。");
            if(IsHandRecord(field.Offset))
            {
                var expected=ReferenceEquals(bytes,field.Value)?field.Old:field.Value;
                if(BitConverter.ToInt32(expected,4)==0 && BitConverter.ToInt32(bytes,4)==1)
                {
                    int held=0;
                    foreach(long cell in data.Board.Cards)if(IntAt(h,cell+4)==1)held++;
                    Check(held<HandLimit,"游戏中已持有 5 张手牌，请重新读取。");
                }
                Check(Changes.Equal(Read(h,pos,CardSize),expected),Changed);
            }
            if(!WriteProcessMemory(h,pos,bytes,(IntPtr)field.Length,out var written) || (int)written!=field.Length)
                throw new IOException("写入未完成，系统错误 "+Marshal.GetLastWin32Error());
        }
        // Ignore animated UI state. Require both the allocation and editable records to still be identical.
        private static void VerifyStable(GameData a,GameData b)
        {
            void Segment(int start,int end)
            {
                for(int i=start;i<end;i++)if(a.Data[i]!=b.Data[i])throw new InvalidDataException(Changed);
            }
            Check(ReferenceEquals(a.LiveSession,b.LiveSession) && BoardBinding.Same(a.Board,b.Board)
                && DungeonBinding.Same(a.Dungeon,b.Dungeon),Changed);
            Segment(Origin,BagEnd);Segment(BoardFlag,LiveHandEnd);Segment(DungeonLevel,DungeonLevel+8);Segment(Team,TeamEnd);
        }
        internal GameData Apply(GameData before,GameData after)
        {
            Check(before.Live && after.Live,"实时连接需要游戏快照。");
            before.Validate();after.Validate();
            var edits=Changes.Fields(before,after);
            Check(edits.Count>0,"没有待写入的数据。");
            var state=Transaction(before,after,edits);
            lastBefore=before.Copy();lastAfter=state.Copy();
            return state;
        }
        internal List<ReviewRow> RevertPreview()
        {
            Check(CanRevert,"当前连接内没有可回退的记录。");
            var list=Changes.Report(lastBefore,lastAfter);
            foreach(var row in list){var t=row.Before;row.Before=row.After;row.After=t;}
            return list;
        }
        internal GameData Revert()
        {
            Check(CanRevert,"当前连接内没有可回退的记录。");
            var edits=Changes.Fields(lastBefore,lastAfter).Select(f=>new FieldEdit(f.Offset,f.Length,lastAfter.Data,lastBefore.Data)).ToList();
            var result=Transaction(lastAfter,lastBefore,edits);
            lastBefore=lastAfter=null;
            return result;
        }
        private GameData Transaction(GameData before,GameData after,List<FieldEdit> edits)
        {
            Check(ReferenceEquals(before.LiveSession,liveSession) && ReferenceEquals(after.LiveSession,liveSession)
                && BoardBinding.Same(before.Board,after.Board) && DungeonBinding.Same(before.Dungeon,after.Dungeon),Changed);
            edits=LiveRecords(before,after,edits).ToList();
            foreach(var f in edits)AddressOf(f,before);
            using(var h=Handle(pid,true))
            {
                VerifyProcess(true);
                VerifyStable(before,Capture(h));
                var attempted=new Stack<FieldEdit>();
                try
                {
                    foreach(var f in edits)
                    {
                        CheckTarget(h,before,f);
                        Check(Changes.Equal(Read(h,AddressOf(f,before),f.Length),f.Old),Changed);
                        attempted.Push(f);
                        Store(h,f,f.Value,before);
#if TESTS
                        if(attempted.Count==SimulatedFailureAfter)throw new IOException("模拟中断");
#endif
                    }
                    var result=Capture(h);VerifyStable(after,result);
                    ReadAt=DateTime.Now;return result;
                }
                catch(Exception ex)
                {
                    bool failed=false;
                    foreach(var f in attempted)
                    {
                        try
                        {
                            CheckTarget(h,before,f);
                            byte[] now=Read(h,AddressOf(f,before),f.Length);
                            if(Changes.Equal(now,f.Old))continue;
                            if(!Changes.Equal(now,f.Value)){failed=true;continue;}
                            Store(h,f,f.Old,before);
                            if(!Changes.Equal(Read(h,AddressOf(f,before),f.Length),f.Old))failed=true;
                        }
                        catch(Exception){failed=true;break;}
                    }
                    throw new IOException(ex.Message+(failed?" 无法确认完全回退，请勿保存，退出并重新读档。":" 已撤回本次写入，请刷新。"),ex);
                }
            }
        }
    }
}