using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static V3Studio.UiKit;
using Clock=V3Studio.GameLink.GameClock;

namespace V3Studio
{
    public partial class Shell
    {
        private Clock clock;
        private readonly DispatcherTimer meterTick=new DispatcherTimer(DispatcherPriority.Background);
        private double selectedRate=2,observedFps=-1;
        private long frameAt,timeAt;
        private string clockError="";
        private bool hotkeyOn, resumeAfterEdit=true;
        private CheckBox pendingResume;
        private TextBlock rateText,fpsText,observedText,clockHint,clockTarget;
        private Button enableSpeed,restoreSpeed;
        private Border graph;
        private readonly double[] samples=new double[36];
        private int sampleCount;
        private readonly Border[] bars=new Border[36];

        private const int SpeedKey=0x53F8;
        [DllImport("user32.dll",SetLastError=true)]
        private static extern bool RegisterHotKey(IntPtr handle,int id,uint modifiers,uint key);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr handle,int id);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        private HwndSource shortcutSource;
        private IntPtr shortcutWindow;

        private static string Rate(double value)=>value.ToString("0.##",CultureInfo.InvariantCulture)+"×";
        private void InitSpeed()
        {
            meterTick.Interval=TimeSpan.FromMilliseconds(500);
            meterTick.Tick+=ReadMeter;
            StopSpeed.Click+=(s,e)=>StopAcceleration();
            Closed+=(s,e)=>ReleaseClock();
        }
        private void ResetSpeedView()
        {
            rateText=fpsText=observedText=clockHint=clockTarget=null;
            enableSpeed=restoreSpeed=null;
            graph=null;Array.Clear(bars,0,bars.Length);
        }
        private void RefreshSpeedBadge()
        {
            bool active=clock?.IsRunning==true;
            if(!active && pendingResume!=null)
            {
                pendingResume.IsChecked=false;
                pendingResume.IsEnabled=false;
                pendingResume.Content=Locale.T("倍速已关闭，本次操作后保持 1×");
            }
            StopSpeed.Visibility=active?Visibility.Visible:Visibility.Collapsed;
            StopSpeed.Content=active?Rate(clock.Target)+Locale.T("  ·  恢复原速"):Locale.T("恢复原速");
        }
        private void ReleaseClock()
        {
            DisableShortcut();
            meterTick.Stop();
            clock?.Dispose();clock=null;
            frameAt=timeAt=sampleCount=0;observedFps=-1;
            Array.Clear(samples,0,samples.Length);
            RefreshSpeedBadge();
        }
        private void ReadMeter(object sender,EventArgs e)
        {
            var c=clock;
            if(c==null)return;
            try
            {
                if(c.LastError!=null)throw new InvalidOperationException(c.LastError);
                long t=Stopwatch.GetTimestamp(),n=c.Counter();
                double seconds=(t-timeAt)/(double)Stopwatch.Frequency;
                if(timeAt!=0 && seconds>0.10 && n>=frameAt)
                {
                    observedFps=(n-frameAt)/seconds;
                    samples[sampleCount%samples.Length]=observedFps;
                    sampleCount++;
                }
                frameAt=n;timeAt=t;
                RefreshRate();
            }
            catch(Exception ex)
            {
                bool was=StopSpeed.Visibility==Visibility.Visible;
                ReleaseClock();
                clockError=Locale.T("计时连接已断开。")+Detail(ex);
                if(was)message=Locale.T("游戏倍速已停止");
                if(tab==Tab.Speed && !InOverlay)Draw(true);else UpdateFooter();
            }
        }
        private void BeginMeter()
        {
            ReleaseClock();
            try
            {
                clock=Clock.Open(connection);
                frameAt=clock.Counter();timeAt=Stopwatch.GetTimestamp();
                clockError="";meterTick.Start();
            }
            catch(Exception ex){ReleaseClock();clockError=Detail(ex);}
        }
        private void EnableAcceleration()
        {
            if(clock==null)BeginMeter();
            if(clock==null){Draw(true);return;}
            Attempt(()=>
            {
                try{clock.Set(selectedRate);clockError="";}
                finally{RefreshRate();RefreshSpeedBadge();UpdateFooter();}
            });
        }
        private void StopAcceleration()
        {
            clock?.Stop();
            RefreshRate();RefreshSpeedBadge();UpdateFooter();
        }
        private string SpeedNotice()
        {
            if(clock?.IsRunning==true)return Locale.T("写入时会暂停本窗口的倍速。");
            return Live && Clock.HasController(connection.ProcessId)?Locale.T("另一个工坊窗口正在控制倍速，请先在原窗口恢复 1×。"):"";
        }
        private CheckBox ResumeChoice()
        {
            double rate=clock?.Target??1;
            if(rate<=1 || !clock.Matches(connection))return null;
            pendingResume=new CheckBox{Content=Locale.T("本次核对成功后恢复 ")+Rate(rate)+Locale.T(" 倍速"),IsChecked=resumeAfterEdit}
                .With(Locale.T("仅对本次操作生效。取消勾选后，完成操作时保持 1×。"));
            return pendingResume;
        }
        // Read the running target at confirmation. The highlighted preset might not be active.
        private void CompleteLiveEdit(Func<GameData> edit,CheckBox choice,string result,string details=null)
        {
            var controller=clock;
            var link=connection;
            double prior=controller?.Target??1;
            bool resume=prior>1 && choice?.IsChecked==true;
            StopAcceleration();
            long frame=-1;
            string problem=null;
            if(resume)
            {
                try{frame=controller.EditFrame(link);}
                catch(Exception ex){problem=Detail(ex);}
            }
            GameData state;
            try{state=edit();}
            catch(Exception ex) when(prior>1)
            {
                throw new System.IO.IOException(Detail(ex)+Locale.T(" 倍速已关闭，请先核对游戏状态。"),ex);
            }
            // Both Apply and Revert return only after the full read-back succeeds.
            // A clock failure here must not be reported as a failed edit or retry the write.
            ResetDrawBaseline();bindings.Clear();session.Reset(state);StartMonitor();
            if(resume && problem==null)
            {
                try
                {
                    GameData.Check(controller==clock && link==connection && controller.EditFrame(link)>=frame,
                        Locale.T("计时连接已变化或帧计数已重置。"));
                    controller.Set(prior);
                    clockError="";
                }
                catch(Exception ex){problem=Detail(ex);}
            }
            string speed=prior<=1?"":problem!=null?Locale.T("倍速未恢复"):resume?Locale.T("已恢复 ")+Rate(prior)+Locale.T(" 倍速"):Locale.T("已恢复原速 1×");
            message=result+(speed==""?"":" · "+speed);
            Draw(details!=null);
            if(details!=null || problem!=null)
            {
                string note=speed==""?"":speed+"。";
                if(problem!=null)note+=problem+Locale.T(" 请在画面稳定后手动启用倍速。");
                Alert(details!=null?Locale.T("已应用到游戏"):Locale.T("已撤回上次实时写入"),note+(details??""));
            }
        }
        private void RefreshRate()
        {
            if(rateText==null || tab!=Tab.Speed)return;
            double actual=observedFps/60.0;
            bool active=clock?.IsRunning==true;
            var target=clock?.Target??1;
            bool another=!active && clock!=null && Clock.HasController(clock.ProcessId);
            rateText.Text=clock==null?"—":another?Locale.T("未启用"):Rate(target);
            rateText.Foreground=Paint(active?Accent:Ink);
            observedText.Text=observedFps<0?"—":actual.ToString("0.00")+"×";
            fpsText.Text=observedFps<0?"—":observedFps.ToString("0.0");
            if(another)
            {
                clockHint.Text=Locale.T("另一个工坊窗口正在控制倍速。请先在左下角显示「恢复原速」的窗口关闭倍速，再在这里启用。");
                clockHint.Foreground=Paint("#956416");
            }
            else if(active && observedFps>=0 && actual<target*0.83)
            {
                clockHint.Text=Locale.T("实测速度低于目标，可能受显卡负载、垂直同步或当前场景限制。");
                clockHint.Foreground=Paint("#956416");
            }
            else
            {
                clockHint.Text=clock==null?Locale.T("读取游戏计时后显示实际速度。"):active?Locale.T("正在调速。返回游戏即可生效，切换到其他页面也会继续运行。"):Locale.T("仅在读取计时。点击启用后才会调整游戏速度。");
                clockHint.Foreground=Paint(active?Green:Muted);
            }
            clockTarget.Text=Locale.T("目标  ")+Rate(selectedRate)+Locale.T("   ·   约 ")+(selectedRate*60).ToString("0")+Locale.T(" 帧/秒");
            enableSpeed.Content=active?(target==selectedRate?Locale.T("加速中"):Locale.T("切换至 ")+Rate(selectedRate)):Locale.T("启用倍速");
            enableSpeed.IsEnabled=clock!=null && !another && (!active || target!=selectedRate);
            restoreSpeed.IsEnabled=active;
            if(graph==null)return;
            for(int j=0;j<bars.Length;j++)
            {
                int pos=sampleCount-bars.Length+j;
                var bar=bars[j];if(bar==null)continue;
                var value=pos<0?-1:samples[pos%bars.Length];
                bar.Height=value<0?3:Math.Max(3,Math.Min(50,value/240*50));
                bar.Background=Paint(value<0?"#E7EAF3":value>=72?"#EA3675":"#269A88");
                bar.ToolTip=value<0?null:value.ToString("0.0")+Locale.T(" 帧/秒");
            }
        }
        private void DisableShortcut()
        {
            if(!hotkeyOn)return;
            UnregisterHotKey(shortcutWindow,SpeedKey);
            shortcutSource?.RemoveHook(SpeedShortcut);
            shortcutSource=null;hotkeyOn=false;
        }
        private void ActivateShortcut(CheckBox option)
        {
            if(hotkeyOn)return;
            shortcutWindow=new WindowInteropHelper(this).Handle;
            shortcutSource=HwndSource.FromHwnd(shortcutWindow);
            if(shortcutSource==null || !RegisterHotKey(shortcutWindow,SpeedKey,0x4001,0x77))
            {
                option.IsChecked=false;
                Alert(Locale.T("快捷键不可用"),Locale.T("Alt + F8 已被其他程序占用或系统拒绝了注册。仍可使用倍速页按钮。"));return;
            }
            hotkeyOn=true;
            shortcutSource.AddHook(SpeedShortcut);
        }
        private IntPtr SpeedShortcut(IntPtr hwnd,int messageId,IntPtr key,IntPtr payload,ref bool handled)
        {
            if(messageId!=0x0312 || key.ToInt32()!=SpeedKey || !hotkeyOn || clock==null)return IntPtr.Zero;
            handled=true;
            GetWindowThreadProcessId(GetForegroundWindow(),out uint owner);
            if(owner!=clock.ProcessId && GetForegroundWindow()!=hwnd)return IntPtr.Zero;
            if(clock.IsRunning)StopAcceleration();
            else if(!InOverlay)EnableAcceleration();
            return IntPtr.Zero;
        }

        private UIElement SpeedPage()
        {
            if(Live && clock==null && string.IsNullOrEmpty(clockError))BeginMeter();
            bool linked=clock!=null;
            Subheading.Text=Locale.T("Steam 2186010   /   只调整游戏运行速度，存档保持不变");
            if(linked)
                HeadActions.Add(Badge(Locale.T("已连接 · PID ")+clock.ProcessId).Gap(0,0,10),
                    ButtonFor(Locale.T("断开计时"),()=>{ReleaseClock();clockError=Locale.T("本窗口已断开计时。");Draw(true);}));
            else HeadActions.Add(ButtonFor(Locale.T("读取游戏帧率"),()=>{BeginMeter();Draw(true);},"dark"));

            FrameworkElement Value(string caption,out TextBlock value,string sub,string tint)
            {
                value=Txt("—",29,tint,true).Gap(0,4);
                value.FontFamily=new FontFamily("Segoe UI");
                return Col(Txt(caption,12.5,Muted,true),value,Txt(sub,11.5,Muted));
            }
            var meter=Tiles(3,
                Value(Locale.T("本窗口设定"),out rateText,Locale.T("1× 为游戏原速"),Ink),
                Value(Locale.T("实测倍率"),out observedText,Locale.T("按每秒 60 个逻辑帧估算"),Green),
                Value(Locale.T("逻辑帧 / 秒"),out fpsText,Locale.T("每 0.5 秒更新"),Ink));
            var band=Tiles(bars.Length).High(52);
            for(int i=0;i<bars.Length;i++)
            {
                bars[i]=new Border{CornerRadius=new CornerRadius(2),Background=Paint("#E7EAF3"),VerticalAlignment=VerticalAlignment.Bottom,Height=3};
                band.Add(bars[i].Gap(2));
            }
            graph=Box(band,8,Soft,7,"Transparent").Gap(0,15,0,0);
            var history=Box(Col(meter,graph),18);

            var choices=Tiles(Clock.Choices.Length-1);
            var opts=new Button[Clock.Choices.Length-1];
            void Highlight()
            {
                for(int j=0;j<opts.Length;j++)
                {
                    bool chosen=selectedRate==Clock.Choices[j+1];var option=opts[j];
                    option.Foreground=Paint(chosen?Accent:Ink);
                    option.Background=Paint(chosen?Pale:"White");
                    option.BorderBrush=Paint(chosen?Accent:"#DADFEB");
                }
            }
            for(int i=1;i<Clock.Choices.Length;i++)
            {
                double value=Clock.Choices[i];
                var b=ButtonFor(Rate(value),()=>{selectedRate=value;Highlight();RefreshRate();}).High(43);
                b.FontFamily=new FontFamily("Segoe UI");b.FontSize=16;b.Padding=new Thickness(4,3,4,3);
                opts[i-1]=b;choices.Add(b.Gap(4));
            }
            Highlight();
            clockTarget=Txt("",12.5,Muted);
            enableSpeed=ButtonFor(Locale.T("启用倍速"),EnableAcceleration,"primary").Wide(136);
            restoreSpeed=ButtonFor(Locale.T("恢复 1×"),StopAcceleration).Wide(100);
            var hotkey=new CheckBox{Content=Locale.T("Alt + F8 切换倍速与原速"),IsChecked=hotkeyOn,IsEnabled=linked,VerticalAlignment=VerticalAlignment.Center}
                .With(Locale.T("可选全局快捷键，仅在游戏或工坊位于前台时响应。断开或退出后释放。"));
            hotkey.Checked+=(s,e)=>ActivateShortcut(hotkey);
            hotkey.Unchecked+=(s,e)=>DisableShortcut();
            var autoResume=new CheckBox{Content=Locale.T("修改或回退成功后恢复倍速"),IsChecked=resumeAfterEdit}
                .With(Locale.T("仅在操作前已开启倍速时恢复。可在确认窗口单独取消，本设置只对当前窗口有效。"));
            autoResume.Checked+=(s,e)=>resumeAfterEdit=true;
            autoResume.Unchecked+=(s,e)=>resumeAfterEdit=false;
            clockHint=Note("");
            var action=Pair(Col(hotkey,autoResume.Gap(0,8)),Row(restoreSpeed.Gap(0,0,9),enableSpeed));
            var settings=Box(Col(Pair(Subtitle(Locale.T("选择倍率")),clockTarget),choices.Gap(-4,14,-4,14),action,
                Rule(12),clockHint),18);
            var notice=linked?null:Info(string.IsNullOrEmpty(clockError)?Locale.T("启动游戏后点「读取游戏帧率」。可以直接使用倍速，无需打开存档。"):clockError,!string.IsNullOrEmpty(clockError)).Gap(0,0,0,12);
            var warning=Info(Locale.T("建议从 1.5× 开始。即时操作和动画也会加快，遇到判定、过场或保存时先恢复 1×。断开计时或关闭工坊会停止加速。"));
            RefreshRate();
            return Scroll(Col(notice,settings,history.Gap(0,12),warning.Gap(0,12)));
        }
    }
}