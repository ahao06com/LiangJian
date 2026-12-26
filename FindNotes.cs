using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class Rack {
 // Keep storage order intact so unpinning restores the original position.
 List<Paper> Ordered(){return model.Notes.OrderByDescending(n=>n.Pin).ToList();}
 void TogglePin(Paper n){
  n.Pin=n.Pin==0?model.Notes.Max(p=>p.Pin)+1:0;
  model.Page=Ordered().IndexOf(n)/count;
  Change();Draw();
 }
 static int MatchAt(string s,string q){return (s??"").IndexOf(q,StringComparison.OrdinalIgnoreCase);}
 static string Snippet(Paper n,string q){
  string s=n.Body??"",prefix="";
  int at=MatchAt(s,q);
  if(at<0 || (q.Length==0 && String.IsNullOrWhiteSpace(s))){
   s=n.Source??"";at=MatchAt(s,q);prefix="来源 · ";
   if(at<0 || s.Length==0)return null;
  }
  int start=Math.Max(0,at-10),len=Math.Min(68,s.Length-start);
  return prefix+(start>0?"…":"")+s.Substring(start,len).Replace("\r","").Replace("\n"," ")+(start+len<s.Length?"…":"");
 }
 void FindNotes(){
  var panel=new StackPanel{Margin=new Thickness(16)};
  var win=PanelWindow("晾笺 · 搜索正文或来源",panel);
  win.Width=440;
  var input=new TextBox{Padding=new Thickness(8),FontSize=16};
  var info=new TextBlock{Margin=new Thickness(0,10,0,10),FontSize=12};
  var list=new ListBox{Height=300,HorizontalContentAlignment=HorizontalAlignment.Stretch};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  panel.Children.Add(input);panel.Children.Add(info);panel.Children.Add(list);
  var notes=Ordered();
  Paper selected=null;
  Action open=()=>{
   var row=list.SelectedItem as ListBoxItem;
   if(row!=null){selected=(Paper)row.Tag;win.Close();}
  };
  Action refresh=()=>{
   list.Items.Clear();
   string q=input.Text.Trim();
   for(int i=0;i<notes.Count;i++){
    var n=notes[i];
    string preview=Snippet(n,q);
    if(preview==null)continue;
    var block=new StackPanel{Margin=new Thickness(5)};
    block.Children.Add(new TextBlock{Text="第 "+(i/count+1)+" 页  ·  第 "+(i+1)+" 张"+(n.Pin>0?"    ↑ 已置顶":"")+(n.Done?"    ✓ 已完成":""),FontSize=12,Opacity=.75});
    block.Children.Add(new TextBlock{Text=preview,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,0)});
    var row=new ListBoxItem{Tag=n,Content=block,Cursor=Cursors.Hand};
    row.PreviewMouseLeftButtonUp+=(s,e)=>{e.Handled=true;list.SelectedItem=s;open();};
    list.Items.Add(row);
   }
   info.Text=list.Items.Count==0?"没有匹配的便签，试试其他关键词":list.Items.Count+" 张便签    ↑↓ 选择    Enter 打开    Esc 关闭";
   if(list.Items.Count>0){list.SelectedIndex=0;list.ScrollIntoView(list.SelectedItem);}
  };
  input.TextChanged+=(s,e)=>refresh();
  win.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape){e.Handled=true;win.Close();}
   else if(e.Key==Key.Enter){e.Handled=true;open();}
   else if((e.Key==Key.Up || e.Key==Key.Down) && list.Items.Count>0){
    e.Handled=true;
    list.SelectedIndex=Math.Max(0,Math.Min(list.Items.Count-1,list.SelectedIndex+(e.Key==Key.Up?-1:1)));
    list.ScrollIntoView(list.SelectedItem);
   }
  };
  win.Loaded+=(s,e)=>input.Focus();
  refresh();win.ShowDialog();
  int index=Ordered().IndexOf(selected);
  if(index<0)return;
  model.Fold=false;model.Page=index/count;Change();Draw();
  var editor=editors[index%count];
  editor.Focus();
  string query=input.Text.Trim();
  int pos=MatchAt(editor.Text,query);
  if(pos>=0 && query.Length>0){
   editor.UpdateLayout();editor.Select(pos,query.Length);
   int line=editor.GetLineIndexFromCharacterIndex(pos);
   if(line>=0)editor.ScrollToLine(line);
  }
 }
 void TestFind(){
  model=new Shelf();
  for(int i=0;i<8;i++)model.Notes.Add(new Paper{Body="记录"+i});
  var target=model.Notes[6];target.Done=true;target.Body=new string('字',200)+"Hello清单";
  target.Source="https://example.org/story";
  Opacity=0;Draw();Show();
  TogglePin(target);TogglePin(model.Notes[7]);
  if(!Save())throw new Exception("save pins");
  model=Read();target=model.Notes[6];
  if(Ordered()[0]!=model.Notes[7] || Ordered()[1]!=target || model.Page!=0)throw new Exception("pin order");
  TogglePin(target);
  if(Ordered()[7]!=target || Snippet(target,"STORY")==null || Snippet(target,"不存在")!=null)throw new Exception("restore/source");
  model.Page=0;Draw();
  Dispatcher.BeginInvoke(new Action(()=>{
   var dialog=OwnedWindows[0];
   dialog.Opacity=0;
   var children=((StackPanel)dialog.Content).Children;
   ((TextBox)children[0]).Text="hello清单";
   var results=(ListBox)children[2];
   if(results.Items.Count!=1){dialog.Close();return;}
   ((ListBoxItem)results.Items[0]).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonUpEvent});
  }));
  FindNotes();
  if(model.Page!=7/count || editors[7%count].SelectedText!="Hello清单")throw new Exception("find and select");
  Close();
 }
}
