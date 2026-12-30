using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class LibraryWindow
{
    sealed record Entry(Guid Id,DateTime Time,RunSummary Data,string Folder)
    {
        public string Label=>$"{Time:yyyy-MM-dd HH:mm:ss}    {Data.backend}   {Data.machine}    {Data.outcome}   {Data.durationMs} ms    {Id}";
    }
    readonly List<Entry> records=new();
    void RefreshHistory(){
        records.Clear();
        try{
            foreach(var dir in ReportStore.Completed(AppContext.BaseDirectory).OrderByDescending(d=>d.LastWriteTimeUtc).Take(500)){
                try{
                    var data=Exchange.Read<RunSummary>(Path.Combine(dir.FullName,"summary.json"),16384);
                    data.Validate();
                    records.Add(new(Guid.Parse(dir.Name),File.GetLastWriteTime(Path.Combine(dir.FullName,"done")),data,dir.FullName));
                }catch(Exception){continue;}
            }
            Search(null,null);
        }catch(Exception){Status("InvalidFile");}
    }
    void Reload(object sender,RoutedEventArgs e)=>RefreshHistory();
    void Search(object sender,TextChangedEventArgs e){
        if(History!=null)History.ItemsSource=records.Where(item=>item.Label.Contains(Filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
    }
    Entry[] Selected()=>History.SelectedItems.Cast<Entry>().OrderBy(r=>r.Time).ToArray();
    string Summary(RunSummary s)=>string.Format(Loc.Text("RunSummary"),s.backend,s.outcome,
        s.failedStep>0?$"{s.failedStep} ({s.operations[s.failedStep-1]})":"—",s.durationMs,s.frames);
    void Open(object sender,RoutedEventArgs e){
        var runs=Selected();
        if(runs.Length!=1){Status("RunsHint");return;}
        var report=Path.Combine(runs[0].Folder,"report.html");
        try{
            if((File.GetAttributes(report)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            Process.Start(new ProcessStartInfo(report){UseShellExecute=true});
        }catch(Exception){Status("InvalidFile");}
    }
    void Compare(object sender,RoutedEventArgs e){
        var runs=Selected();
        if(runs.Length is <1 or >2){Status("RunsHint");return;}
        Detail.Text=string.Join(Environment.NewLine,runs.Select(r=>Summary(r.Data)));
        if(runs.Length==2){
            var left=runs[0].Data;
            var right=runs[1].Data;
            var diff=JsonSerializer.SerializeToElement(RunSummary.Compare(left,right));
            Detail.Text+=Environment.NewLine+string.Format(Loc.Text("Changes"),right.durationMs-left.durationMs,
                diff.GetProperty("firstOperationDifference").ToString() is {Length:>0} step?step:"—");
        }
    }
    void ExportSummary(object sender,RoutedEventArgs e){
        var runs=Selected();
        if(runs.Length==0){Status("RunsHint");return;}
        try{
            var json=JsonSerializer.Serialize(new{runs=runs.Select(r=>new {r.Id,r.Time,r.Data}),
                comparison=runs.Length==2?RunSummary.Compare(runs[0].Data,runs[1].Data):null},new JsonSerializerOptions{WriteIndented=true});
            var picker=new Microsoft.Win32.SaveFileDialog{FileName="results",Filter="JSON (*.json)|*.json|HTML (*.html)|*.html",AddExtension=true};
            if(picker.ShowDialog(this)!=true)return;
            if(picker.FilterIndex==2)json="<!doctype html><meta charset=utf-8><title>Ego Desktop</title><h1>Ego Desktop</h1><pre>"+
                WebUtility.HtmlEncode(string.Join("\n",runs.Select(r=>r.Label+"\n"+Summary(r.Data)))+"\n\n"+json)+"</pre>";
            File.WriteAllText(picker.FileName,json);
        }catch(Exception){Status("InvalidFile");}
    }
    static BitmapSource FirstImage(Entry entry){
        using var stream=new MemoryStream(Exchange.Bytes(Path.Combine(entry.Folder,"screen-1.png"),64*1024*1024));
        var frame=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand).Frames[0];
        if((long)frame.PixelWidth*frame.PixelHeight>10000000)throw new InvalidDataException();
        var converted=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
        var cached=new CachedBitmap(converted,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        cached.Freeze();
        return cached;
    }
    internal static (BitmapSource Image,int Changed) Difference(BitmapSource before,BitmapSource after){
        int w=after.PixelWidth,h=after.PixelHeight,stride=w*4;
        if(w!=before.PixelWidth || h!=before.PixelHeight)throw new InvalidDataException();
        var left=new byte[stride*h];
        var right=new byte[left.Length];
        before.CopyPixels(left,stride,0);after.CopyPixels(right,stride,0);
        int changed=0;
        for(int i=0;i<right.Length;i+=4){
            if(left.AsSpan(i,4).SequenceEqual(right.AsSpan(i,4))){
                right[i]/=3;right[i+1]/=3;right[i+2]/=3;
            }else{
                changed++;
                right[i]=68;right[i+1]=96;right[i+2]=255;right[i+3]=255;
            }
        }
        var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,right,stride);
        image.Freeze();
        return (image,changed);
    }
    async void Images(object sender,RoutedEventArgs e){
        try{
            var runs=Selected();
            if(runs.Length!=2)throw new InvalidDataException();
            var (source,count)=await System.Threading.Tasks.Task.Run(()=>Difference(FirstImage(runs[0]),FirstImage(runs[1])));
            if(!IsVisible)return;
            var ratio=count/(double)(source.PixelWidth*source.PixelHeight);
            new Window{Owner=this,Title=$"{Loc.Text("DiffImage")} · {count:N0} px ({ratio:P2})",
                Width=940,Height=650,Content=new Image{Source=source,Stretch=Stretch.Uniform},Background=Palette.Stage,
                WindowStartupLocation=WindowStartupLocation.CenterOwner}.ShowDialog();
        }catch(Exception){Status("MissingImages");}
    }
}
