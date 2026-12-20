using System;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Threading;

namespace V3Studio
{
    public partial class Shell
    {
        private readonly DrawLog drawLog=new DrawLog();
        private readonly DrawTracker drawTracker=new DrawTracker();
        private readonly DispatcherTimer drawMonitor=new DispatcherTimer(DispatcherPriority.Background);
        private int drawEpoch;
        private bool sampling,paused,drawViewPending,otherRecorder;
        private void RefreshDrawDetails()
        {
            if(tab!=Tab.Draws)return;
            if(InOverlay)drawViewPending=true;
            else refreshDraws?.Invoke();
        }
        private string monitorError="";
        private DrawSample lastDraw;
        private Action refreshDraws;
        private void InitDrawMonitor()
        {
            drawMonitor.Interval=TimeSpan.FromMilliseconds(200);
            drawMonitor.Tick+=OnDrawTick;
        }
        private void StartDrawMonitor()
        {
            if(!Live || paused || drawMonitor.IsEnabled)return;
#if !GUICHECKS
            drawMonitor.Start();OnDrawTick(null,EventArgs.Empty);
#endif
        }
        private void ResetDrawBaseline()
        {
            drawEpoch++;lastDraw=null;monitorError="";drawTracker.Reset();
        }
        private void EndDrawMonitor()
        {
            drawMonitor.Stop();ResetDrawBaseline();drawLog.Release();drawLog.Flush();otherRecorder=false;
        }
        private void TakeSample(DrawSample sample,DateTime utc)
        {
            bool viewChanged=sample==null?lastDraw!=null:!sample.SameOwner(lastDraw) ||
                sample.Unsynced!=lastDraw.Unsynced || !DrawOdds.Same(sample.Odds,lastDraw.Odds);
            var previous=drawTracker.Previous;
            bool heldElsewhere=sample!=null && Live && !drawLog.Claim(connection.ProcessId);
            if(sample==null)drawLog.Release();
            viewChanged|=otherRecorder!=heldElsewhere;
            otherRecorder=heldElsewhere;
            bool recovered=monitorError.Length!=0;
            lastDraw=sample;monitorError="";
            var b=drawTracker.Observe(otherRecorder?null:sample,utc);
            if(b!=null)drawLog.Add(b);
            if(b!=null || viewChanged || recovered || previous!=drawTracker.Previous)
            {
                if(b!=null)drawPage=0;
                RefreshDrawDetails();
            }
        }
        private async void OnDrawTick(object sender,EventArgs e)
        {
            if(sampling || !Live || paused || exited)return;
            int version=drawEpoch;var link=connection;
            sampling=true;
            try
            {
                var sample=await Task.Run(()=>link.ReadDraw());
                if(drawEpoch!=version || !Live || connection!=link)return;
                TakeSample(sample,DateTime.UtcNow);
                drawMonitor.Interval=TimeSpan.FromMilliseconds(sample==null?600:180);
            }
            catch(Exception ex)
            {
                if(drawEpoch!=version || !Live || connection!=link)return;
                if(!link.GameStillRunning()){EndDrawMonitor();return;}
                var text=Detail(ex);
                if(text==monitorError)return;
                monitorError=text;
                RefreshDrawDetails();
            }
            finally{sampling=false;}
        }
    }
}
