using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class LibraryWindow : Window
{
    sealed record Scenario(Guid Id,string Label,string Json);
    static string Root=>Resolution.FileAt("scenarios");
    static string FileFor(Guid id)=>Path.Combine(Root,id+".json");
    Scenario current;
    string original="";
    bool selecting;
    Process process;
    public LibraryWindow(){
        InitializeComponent();Ui.WatchWorkArea(this);Loc.Apply(this);
        SourceInitialized+=delegate{Ui.Caption(this,Palette.Ground,Palette.Ink);};
        Closing+=(_,e)=>{
            if(process!=null){Cancel(null,null);e.Cancel=true;}
            else if(!CanDiscard())e.Cancel=true;
        };
        LoadCases(null);
        RefreshHistory();
    }
    bool CanDiscard()=>Editor.Text==original || MessageBox.Show(this,Loc.Text("Unsaved"),Title,
        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    void Status(string key)=>Feedback.Text=Loc.Text(key);
    void LoadCases(Guid? prefer){
        var items=new List<Scenario>();
        selecting=true;
        try{
            Directory.CreateDirectory(Root);
            if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            foreach(var file in new DirectoryInfo(Root).EnumerateFiles("*.json").OrderByDescending(f=>f.LastWriteTimeUtc).Take(100)){
                if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name),"D",out var id))continue;
                try{
                    var t=global::Template.Parse(Encoding.UTF8.GetString(Exchange.Bytes(file.FullName,512*1024)));
                    items.Add(new(id,t.title,t.Export()));
                }catch(Exception){Status("BadCase");}
            }
            Cases.ItemsSource=items;
            current=items.FirstOrDefault(item=>item.Id==prefer)??items.FirstOrDefault();
            Cases.SelectedItem=current;
            Editor.Text=current?.Json??"";
            original=Editor.Text;
            StepsView();
        }catch(Exception){Status("InvalidFile");}
        finally{selecting=false;}
    }
    void SelectCase(object sender,SelectionChangedEventArgs e){
        if(selecting)return;
        selecting=true;
        if(CanDiscard()){
            current=Cases.SelectedItem as Scenario;
            Editor.Text=current?.Json??"";
            original=Editor.Text;
            StepsView();
        }else Cases.SelectedItem=current;
        selecting=false;
    }
    void Draft(string text){
        selecting=true;Cases.SelectedItem=null;current=null;selecting=false;
        original="";Editor.Text=text;StepsView();TitleInput.Focus();TitleInput.SelectAll();
    }
    void New(object sender,RoutedEventArgs e){
        if(CanDiscard())Draft(new Template(Loc.Text("NewCase"),[new("attach"),new("snapshot")],[]).Export());
    }
    void Import(object sender,RoutedEventArgs e){
        var picker=new OpenFileDialog{Filter="JSON (*.json)|*.json"};
        if(!CanDiscard() || picker.ShowDialog(this)!=true)return;
        try{
            var json=Encoding.UTF8.GetString(Exchange.Bytes(picker.FileName,512*1024)).TrimStart('\ufeff');
            Draft(global::Template.Parse(json).Export());
        }catch(Exception){Status("BadCase");}
    }
    void Save(object sender,RoutedEventArgs e){
        try{
            var item=global::Template.Parse(Editor.Text);
            if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            var id=current?.Id??Guid.NewGuid();
            if(current!=null && global::Template.Parse(Encoding.UTF8.GetString(Exchange.Bytes(FileFor(id),512*1024))).Export()!=current.Json)
                throw new IOException();
            Exchange.Write(FileFor(id),item);
            LoadCases(id);
            Status("CaseSaved");
        }catch(Exception){Status("BadCase");}
    }
    void WriteExport(string name,string content,string filter){
        var picker=new SaveFileDialog{FileName=name,Filter=filter};
        if(picker.ShowDialog(this)==true)File.WriteAllText(picker.FileName,content);
    }
    void Export(object sender,RoutedEventArgs e){
        try{WriteExport("scenario.json",global::Template.Parse(Editor.Text).Export(),"JSON (*.json)|*.json");}
        catch(Exception){Status("BadCase");}
    }
    sealed record Choice(Backend Kind,CheckBox Selected,List<(int Step,TextBox Value)> Fields);
    DashboardReplay ReviewInputs(Template template){
        var routes=Routes.Load();
        var panel=new StackPanel{Margin=new Thickness(20)};
        var window=new Window{Owner=this,Title=template.title,Width=580,Height=560,MinWidth=370,MinHeight=340,
            Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        panel.Children.Add(new TextBlock{Text=Loc.Text("ReviewTargets"),TextWrapping=TextWrapping.Wrap,FontSize=15});
        var choices=new List<Choice>();
        foreach(var kind in Enum.GetValues<Backend>()){
            if(kind!=routes.Selected && (!routes.Matrix || (kind==Backend.Child?routes.MatrixChild<=0:routes.Link(kind)==null)))continue;
            var check=new CheckBox{Content=routes.Link(kind)?.Label??kind.ToString(),IsChecked=kind==routes.Selected,
                Margin=new Thickness(0,16,0,6),FontWeight=FontWeights.Bold,FontSize=16};
            panel.Children.Add(check);
            var choice=new Choice(kind,check,[]);
            choices.Add(choice);
            for(int i=0;i<template.steps.Length;i++){
                var field=template.Field(template.steps[i],i+1);
                if(field==null)continue;
                var input=new TextBox{Padding=new Thickness(6),VerticalContentAlignment=VerticalAlignment.Center};
                var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
                row.Children.Add(new Label{Content=$"{i+1} · {field}",Width=120,Target=input});
                row.Children.Add(input);
                panel.Children.Add(row);
                choice.Fields.Add((i+1,input));
            }
            if(choice.Fields.Count==0)panel.Children.Add(new TextBlock{Text=Loc.Text("NoArgs")});
        }
        var go=new Button{Content=Loc.Text("RunNow"),Style=(Style)FindResource("main"),Margin=new Thickness(0,24,0,0)};
        panel.Children.Add(go);
        go.Click+=delegate{
            if(MessageBox.Show(window,Loc.Text("ConfirmRun"),Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,
                MessageBoxResult.No)==MessageBoxResult.Yes)window.DialogResult=true;
        };
        if(window.ShowDialog()!=true)return null;
        var targets=choices.Where(x=>x.Selected.IsChecked==true).Select(x=>new ScenarioTarget(x.Kind.ToString(),
            x.Fields.Select(f=>new ScenarioInput(f.Step,f.Value.Text)).ToArray())).ToArray();
        if(targets.Length==0)throw new InvalidDataException();
        foreach(var target in targets)Step.ValidateBatch(template.Bind(target.inputs),true);
        return new(current.Id,template.Digest(),routes.Revision,targets);
    }
    async void Review(object sender,RoutedEventArgs e){
        if(current==null || Editor.Text!=original){Status("BadCase");return;}
        try{
            var request=ReviewInputs(global::Template.Parse(Editor.Text));
            if(request==null)return;
            var utf8=new UTF8Encoding(false);
            var start=new ProcessStartInfo(Resolution.FileAt("EgoDesktop.Mcp.exe"),"--replay"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,StandardInputEncoding=utf8,
                RedirectStandardOutput=true,StandardOutputEncoding=utf8};
            using var child=Process.Start(start);
            process=child;
            Pages.IsEnabled=false;
            CancelRun.Visibility=Visibility.Visible;
            Status("RunningCase");
            var output=child.StandardOutput.ReadToEndAsync();
            await child.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request));
            await child.StandardInput.FlushAsync();
            await child.WaitForExitAsync();
            if(child.ExitCode!=0)throw new InvalidOperationException();
            using var data=JsonDocument.Parse(await output);
            var ids=data.RootElement.GetProperty("runs").EnumerateArray().Select(run=>run.GetProperty("runId").GetGuid()).ToArray();
            Pages.SelectedIndex=1;
            Filter.Text="";
            RefreshHistory();
            foreach(var run in records.Where(r=>ids.Contains(r.Id)))History.SelectedItems.Add(run);
            Detail.Text=string.Join(Environment.NewLine,Selected().Select(r=>Summary(r.Data)));
            Status("NewRun");
        }catch(Exception){RefreshHistory();Status("ExecutionFailed");}
        finally{process=null;Pages.IsEnabled=true;CancelRun.Visibility=Visibility.Collapsed;}
    }
    void Cancel(object sender,RoutedEventArgs e){
        try{process?.StandardInput.Close();}
        catch(IOException){}
    }
}
