using System;
[Serializable] public class DemoContent
{
 public DemoTutorial tutorial; public DemoDocument[] documents; public DemoOrder[] orders; public DemoPuzzle[] puzzles; public string[] flow; public string[] wife; public DemoImp imp; public DemoEnding ending;
}
[Serializable] public class DemoDocument { public string id,title,text,png,storage,moon,moonBack,footer,uvPng,backPng,backUvPng; public float[] inkRect,uvRect,backUvRect; public bool error,renderText; public DemoUvSecret[] secrets; }
[Serializable] public class DemoOrder { public string id,speaker,npc,reward,verification,verifyHint,resultPaper; public string[] intro,papers; public DemoBranch[] branches; public DemoQuestion[] questions,followupQuestions; public DemoOption[] options; public DemoCalls calls; }
[Serializable] public class DemoBranch { public string label,answer; public string[] options; public DemoQuestion[] followups; }
[Serializable] public class DemoQuestion { public string id,label,answer,inspect,document,action,requires,navigation; public string[] followups; }
[Serializable] public class DemoOption { public string id,label,text,requires,response,document; public bool reward,requiresLineBreak; }
[Serializable] public class DemoCalls { public string[] precise,plain,reveal,bridge,market,preserve,erase; public string[] Get(string key) { switch(key){case "precise":return precise;case "plain":return plain;case "reveal":return reveal;case "bridge":return bridge;case "market":return market;case "preserve":return preserve;case "erase":return erase;default:return null;} } }
[Serializable] public class DemoPuzzle { public string id,mode,title,onCompleteDocument,hint,sheet,layout; public DemoPuzzleRow[] rows; public string[] phrases,junk; public DemoLetterPiece[] pieces; public int sheetWidth,sheetHeight; }
[Serializable] public class DemoLetterPiece { public string asset; public float[] assembled,atlas,size; }
[Serializable] public class DemoPuzzleRow { public string[] parts; }
[Serializable] public class DemoImp { public DemoBranch[] branches; public string intro,reveal,outro,document,preserveQuestion,preserveAnswer,eraseQuestion,eraseAnswer; public DemoImpChoice[] choices; }
[Serializable] public class DemoImpChoice { public string label,answer; }
[Serializable] public class DemoEnding { public string always,preserve,erase,unresolved,restored,check,@false,goal,title; }
[Serializable] public class DemoSave { public int step,flowVersion; public string beat; public string[] flags,results; public DemoDocument[] errors; }

[Serializable] public class DemoTutorial { public string board,archive,door,lineBreak; }

[Serializable] public class DemoUvSecret { public string flag; public float[] rect; }
