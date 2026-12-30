using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class LibraryWindow
{
    Template model;
    bool updating;
    void StepsView(){
        try{
            updating=true;
            Raw.IsChecked=false;
            model=Editor.Text.Length==0?null:global::Template.Parse(Editor.Text);
            TitleInput.Text=model?.title??"";
            TitleInput.IsEnabled=model!=null;
            Instructions.Text=Loc.Text(model==null?"NoCase":"StepsHint");
            Editor.Visibility=Visibility.Collapsed;
            StepPanel.Visibility=Visibility.Visible;
            StepList.Items.Clear();
            if(model==null)return;
            for(int i=0;i<model.steps.Length;i++){
                var step=model.steps[i];
                var input=model.Field(step,i+1);
                var info=step.path??step.selector?.name??step.selector?.automationId??
                    (step.x.HasValue?$"({step.x}, {step.y})":step.ms>0?$"{step.ms} ms":"");
                if(input!=null)info+=" · "+input+" · "+Loc.Text("NeedsInput");
                StepList.Items.Add(new ListBoxItem{Content=$"{i+1:00}     {step.op}     {info}",Padding=new Thickness(10,12,10,12)});
            }
            StepList.SelectedIndex=0;
        }finally{updating=false;}
    }
    void SwitchEditor(object s,RoutedEventArgs e){
        if(Raw.IsChecked!=true){
            try{StepsView();return;}
            catch(Exception){Status("BadCase");Raw.IsChecked=true;}
        }
        Editor.Visibility=Visibility.Visible;
        StepPanel.Visibility=Visibility.Collapsed;
        Instructions.Text=Loc.Text("EditHint");
    }
    void Rename(object s,TextChangedEventArgs e){
        if(updating || model==null)return;
        model=model with {title=TitleInput.Text};
        Editor.Text=model.Export();
    }
    void Up(object sender,RoutedEventArgs e)=>ChangeOrder(-1);
    void Down(object sender,RoutedEventArgs e)=>ChangeOrder(1);
    void RemoveStep(object sender,RoutedEventArgs e)=>ChangeOrder(0);
    void ChangeOrder(int delta){
        int from=StepList.SelectedIndex,to=from+delta;
        if(model==null || from<0 || to<0 || to>=model.steps.Length)return;
        var sequence=model.steps.Select((step,i)=>(step,arg:model.arguments.Contains(i+1))).ToList();
        if(delta==0)sequence.RemoveAt(from);
        else (sequence[from],sequence[to])=(sequence[to],sequence[from]);
        UpdateSteps(model with {
            steps=sequence.Select(x=>x.step).ToArray(),
            arguments=sequence.Select((item,i)=>item.arg?i+1:0).Where(n=>n>0).ToArray()
        },to);
    }
    void UpdateSteps(Template candidate,int index){
        try{
            var json=candidate.Export();
            global::Template.Parse(json);
            Editor.Text=json;
            StepsView();
            StepList.SelectedIndex=Math.Min(index,StepList.Items.Count-1);
            StepList.ScrollIntoView(StepList.SelectedItem);
        }catch(Exception){Status("BadCase");}
    }
    void AddStep(object sender,RoutedEventArgs e){
        if(model==null){Status("NoCase");return;}
        var panel=new StackPanel{Margin=new Thickness(22)};
        var popup=new Window{Owner=this,Title=Loc.Text("AddStep"),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=480,SizeToContent=SizeToContent.Height,Content=panel};
        var action=new ComboBox{ItemsSource=new[]{"snapshot","launch","attach","focus","maximize","restore","find","click",
            "invoke","set_value","assert_element","type","press","capture_window","record","stop_record"},SelectedIndex=0,Padding=new Thickness(8)};
        panel.Children.Add(new Label{Content=Loc.Text("StepAction"),Target=action});
        panel.Children.Add(action);
        var value=new TextBox{Padding=new Thickness(8)};
        var label=new Label{Target=value};
        panel.Children.Add(label);
        panel.Children.Add(value);
        void Layout(){
            var op=(string)action.SelectedItem;
            bool selector=op is "find" or "click" or "invoke" or "set_value" or "assert_element";
            value.Visibility=selector || op=="launch"?Visibility.Visible:Visibility.Collapsed;
            label.Content=selector?Loc.Text("StepSelector"):op=="launch"?"C:\\…\\App.exe":Loc.Text("NoArgs");
            if(op is "type" or "press" or "attach")label.Content=Loc.Text("NeedsInput");
        }
        action.SelectionChanged+=delegate{Layout();};
        Layout();
        var add=new Button{Style=(Style)FindResource("main"),Content=Loc.Text("AddStep"),Margin=new Thickness(0,15,0,0)};
        panel.Children.Add(add);
        add.Click+=delegate{popup.DialogResult=true;};
        if(popup.ShowDialog()!=true)return;
        var op=(string)action.SelectedItem;
        var step=op=="launch"?new Step(op,path:value.Text):value.Visibility==Visibility.Visible?
            new Step(op,selector:new Selector(automationId:value.Text)):new Step(op);
        UpdateSteps(model with {steps=[..model.steps,step]},model.steps.Length);
    }
}
