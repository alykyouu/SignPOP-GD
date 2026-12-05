using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

[Serializable] public class LetterProgress { public string id; public int seen, correct, firstTryCorrect; public bool learned; }
[Serializable] public class PlayerProgress {
 public string playerName="Player"; public int level=1, xp, coins, gems, streak, totalSignsLearned;
 public List<LetterProgress> letters=new List<LetterProgress>();
 public int totalCorrectFirstTry, totalQuestions, wrongAttempts;
 public LetterProgress Get(string id) { var p=letters.Find(x=>x.id==id); if(p==null){p=new LetterProgress{id=id};letters.Add(p);} return p; }
}
[Serializable] public class SignQuestion { public string id; public Sprite signSprite; public Texture2D signTexture; public string correctAnswer, category="Alphabet"; }
[Serializable] public class SignCategory { public string id, displayName; public bool playable; public List<SignQuestion> questions=new List<SignQuestion>(); }
[Serializable] public class SignPopSettings { public float masterVolume=1, sfxVolume=1; public bool fullscreen=true; public int resolutionIndex; }
[Serializable] public class SignPopSave { public PlayerProgress progress=new PlayerProgress(); public SignPopSettings settings=new SignPopSettings(); }

public class SignPopGame : MonoBehaviour {
 const int RoundSize=10, LearnThreshold=2;
 static readonly string[] Letters="ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(c=>c.ToString()).ToArray();
 static readonly Color Ink=new Color32(76,58,40,255), Green=new Color32(92,184,119,255), Pale=new Color32(255,249,236,255), Gold=new Color32(247,190,75,255), Rose=new Color32(239,111,131,255);
 SignPopSave save; Canvas canvas; RectTransform root; Font defaultFont; TMP_FontAsset font; Texture2D background; Sprite logo, startButton, buttonShape, topBar, topCatIcon, instructionArt, menuArt, catArt, dogArt;
 List<SignQuestion> deck=new List<SignQuestion>(); int deckIndex, roundScore, firstTryCount, roundXp, roundCoins, attempts; string current="A"; bool answered, firstTry=true;
 GameObject overlay; GameObject activeScreen; GameObject navPanel; List<Button> answerButtons=new List<Button>(); Resolution[] resolutions;
 void Awake(){ Application.targetFrameRate=60; Load(); AudioListener.volume=save.settings.masterVolume; Screen.fullScreen=save.settings.fullscreen; resolutions=Screen.resolutions; if(resolutions!=null&&save.settings.resolutionIndex>=0&&save.settings.resolutionIndex<resolutions.Length){var r=resolutions[save.settings.resolutionIndex];Screen.SetResolution(r.width,r.height,save.settings.fullscreen);} LoadAssets(); buttonShape=CreateButtonShape(); SetupCanvas(); ShowStart(); }
 void OnApplicationQuit(){ Save(); }
 void Load(){ var path=Path.Combine(Application.persistentDataPath,"signpop_save.json"); try{if(File.Exists(path))save=JsonUtility.FromJson<SignPopSave>(File.ReadAllText(path));}catch{} if(save==null)save=new SignPopSave(); if(save.progress==null)save.progress=new PlayerProgress(); if(save.settings==null)save.settings=new SignPopSettings(); }
 void Save(){ try{Directory.CreateDirectory(Application.persistentDataPath);File.WriteAllText(Path.Combine(Application.persistentDataPath,"signpop_save.json"),JsonUtility.ToJson(save,true));}catch(Exception e){Debug.LogWarning("SignPop save failed: "+e.Message);} }
 void LoadAssets(){font=Resources.Load<TMP_FontAsset>("Fonts & Materials/Smile Moon UI SDF");if(!font)font=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF"); background=Resources.Load<Texture2D>("SignPopBackground"); logo=Resources.Load<Sprite>("SignPopLogo"); startButton=LoadSprite("startbutton_clean"); topBar=LoadSprite("top2");topCatIcon=topBar?Sprite.Create(topBar.texture,new Rect(0,0,Mathf.Min(26,topBar.texture.width),Mathf.Min(29,topBar.texture.height)),new Vector2(.5f,.5f),100):null; instructionArt=LoadSprite("instruction");menuArt=LoadSprite("menu"); catArt=LoadSprite("cat"); dogArt=LoadSprite("dog");   }
 Sprite LoadSprite(string name){return Resources.LoadAll<Sprite>("SignPopAssets/"+name).FirstOrDefault();}
 void SetupCanvas(){
  var go=GameObject.Find("SignPop UI");
  if(!go)go=new GameObject("SignPop UI",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
  canvas=go.GetComponent<Canvas>();if(!canvas)canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.overrideSorting=true;canvas.sortingOrder=100;
  foreach(var other in UnityEngine.Object.FindObjectsByType<Canvas>())if(other.gameObject!=go)other.gameObject.SetActive(false);
  var sc=go.GetComponent<CanvasScaler>();if(!sc)sc=go.AddComponent<CanvasScaler>();sc.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;sc.referenceResolution=new Vector2(1920,1080);sc.matchWidthOrHeight=.5f;
  if(!go.GetComponent<GraphicRaycaster>())go.AddComponent<GraphicRaycaster>();
  if(!FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>())new GameObject("EventSystem",typeof(UnityEngine.EventSystems.EventSystem),typeof(UnityEngine.EventSystems.StandaloneInputModule));
  var bgTransform=go.transform.Find("Backdrop");GameObject bg;
  if(!bgTransform){bg=Make(go.transform,"Backdrop",typeof(RawImage));Stretch(bg.GetComponent<RectTransform>());}else bg=bgTransform.gameObject;
  var raw=bg.GetComponent<RawImage>();if(!raw)raw=bg.AddComponent<RawImage>();raw.texture=background;raw.color=background?Color.white:Pale;
  var veilTransform=go.transform.Find("Warm wash");GameObject veil;
  if(!veilTransform){veil=Make(go.transform,"Warm wash",typeof(UnityEngine.UI.Image));Stretch(veil.GetComponent<RectTransform>());}else veil=veilTransform.gameObject;
  veil.GetComponent<UnityEngine.UI.Image>().color=new Color32(255,249,236,20);
  var rootTransform=go.transform.Find("ScreenRoot") as RectTransform;
  if(!rootTransform){rootTransform=(RectTransform)Make(go.transform,"ScreenRoot",typeof(RectTransform)).transform;Stretch(rootTransform);}
  root=rootTransform;
  var preview=root.Find("Start Preview");if(preview)Destroy(preview.gameObject);
 }
 void Update(){
  var kb=Keyboard.current;
  if(kb==null)return;
  if(activeScreen&&activeScreen.name=="Start"&&kb.anyKey.wasPressedThisFrame){ShowMenu();return;}
  if(kb.escapeKey.wasPressedThisFrame){
   if(overlay)CloseExit();
   else if(activeScreen&&(activeScreen.name=="Quiz"||activeScreen.name=="Correct"||activeScreen.name=="Wrong"))ShowExit();
   else ShowMenu();
  }
  if(activeScreen&&activeScreen.name=="Quiz"&&!answered){
   KeyControl[] keys={kb.digit1Key,kb.digit2Key,kb.digit3Key,kb.digit4Key};
   for(int i=0;i<keys.Length&&i<answerButtons.Count;i++)if(keys[i].wasPressedThisFrame)answerButtons[i].onClick.Invoke();
  }
  if(kb.enterKey.wasPressedThisFrame||kb.spaceKey.wasPressedThisFrame){
   if(activeScreen&&activeScreen.name=="Correct"){deckIndex++;ShowQuestion();}
   else if(activeScreen&&activeScreen.name=="Wrong")ShowQuestion(false);
   else if(activeScreen&&activeScreen.name=="Result")StartRound();
  }
 } void NewScreen(string name){CloseNav();if(activeScreen)Destroy(activeScreen);var washTransform=canvas.transform.Find("Warm wash");if(washTransform){var wash=washTransform.GetComponent<Image>();if(wash)wash.color=name=="Start"?new Color32(255,249,236,12):new Color32(255,249,236,24);}activeScreen=Make(root,name,typeof(RectTransform));Stretch(activeScreen.GetComponent<RectTransform>());answerButtons.Clear();AddHeader(activeScreen.transform);}
 void AddStartCatButton(Transform p){var b=Button(p,"Cat Menu",20,Pale,Ink,new Vector2(0,1),new Vector2(.012f,.90f),new Vector2(.075f,.99f),Vector2.zero,Vector2.zero);var label=b.GetComponentInChildren<TMP_Text>();if(label)label.enabled=false;if(topCatIcon){var icon=Make(b.transform,"Cat Icon",typeof(Image));var image=icon.GetComponent<Image>();image.sprite=topCatIcon;image.preserveAspect=true;image.raycastTarget=false;SetRect(icon.GetComponent<RectTransform>(),.12f,.12f,.88f,.88f,0,0,0,0);}else if(label){label.enabled=true;label.text="Menu";}b.onClick.AddListener(ToggleNav);}
void AddHeader(Transform p){var bar=Make(p,"Header",typeof(Image));var barImage=bar.GetComponent<Image>();barImage.color=Color.white;barImage.sprite=topBar;barImage.type=Image.Type.Simple;var parentRect=p as RectTransform;float parentWidth=parentRect?parentRect.rect.width:1920f;float parentHeight=parentRect?parentRect.rect.height:1080f;float aspect=topBar&&topBar.rect.height>0f?topBar.rect.width/topBar.rect.height:1101f/48f;float barHeight=Mathf.Min(parentWidth/aspect,parentHeight*.12f);SetRect(bar.GetComponent<RectTransform>(),0,1,1,1,0,-barHeight,0,0);
  Text(bar.transform,save.progress.coins.ToString(),21,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.44f,0),new Vector2(.50f,1),Vector2.zero);
  Text(bar.transform,save.progress.gems.ToString(),21,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.505f,0),new Vector2(.57f,1),Vector2.zero);
  var hit=Make(bar.transform,"Cat Menu Button",typeof(Image));var hitImage=hit.GetComponent<Image>();hitImage.color=new Color(1,1,1,0);hitImage.raycastTarget=true;SetRect(hit.GetComponent<RectTransform>(),0,0,.055f,1,0,0,0,0);var toggle=hit.AddComponent<Button>();toggle.targetGraphic=hitImage;toggle.onClick.AddListener(ToggleNav);
 }
 void ToggleNav(){if(navPanel){CloseNav();return;}AddNav(root);}
 void CloseNav(){if(navPanel){Destroy(navPanel);navPanel=null;}}
 void AddNav(Transform p){
  navPanel=Card(p,new Vector2(.5f,.5f),new Vector2(.015f,.24f),new Vector2(.215f,.78f));
  Text(navPanel.transform,"Quick Menu",27,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.08f,.83f),new Vector2(.82f,.96f),Vector2.zero);
  var close=Button(navPanel.transform,"×",22,Pale,Ink,new Vector2(.5f,.5f),new Vector2(.83f,.84f),new Vector2(.96f,.96f),Vector2.zero,Vector2.zero);close.onClick.AddListener(CloseNav);
  string[] labels={"Home","Lessons","Practice","Progress"};
  for(int i=0;i<labels.Length;i++){int idx=i;float y=.70f-i*.17f;var b=Button(navPanel.transform,labels[i],21,idx==0||idx==3?new Color32(255,240,224,255):new Color32(232,228,218,255),Ink,new Vector2(.5f,.5f),new Vector2(.09f,y-.06f),new Vector2(.91f,y+.06f),Vector2.zero,Vector2.zero);b.interactable=idx==0||idx==3;b.onClick.AddListener(()=>{CloseNav();if(idx==0)ShowMenu();else if(idx==3)ShowProgress();});}
 } void ShowStart(){NewScreen("Start");if(logo){var im=Make(activeScreen.transform,"Game Logo",typeof(Image));im.GetComponent<Image>().sprite=logo;im.GetComponent<Image>().preserveAspect=true;SetRect(im.GetComponent<RectTransform>(),.23f,.42f,.77f,.85f,0,0,0,0);}
  else Text(activeScreen.transform,"SignPop",84,Ink,TextAlignmentOptions.Center,new Vector2(0,0),new Vector2(.5f,.65f),new Vector2(.5f,.65f),new Vector2(720,150));
  var b=Button(activeScreen.transform,"Click to Start",32,Green,Ink,new Vector2(.5f,.5f),new Vector2(.34f,.30f),new Vector2(.66f,.42f),Vector2.zero,Vector2.zero);if(startButton){b.image.sprite=startButton;b.image.color=Color.white;b.image.type=Image.Type.Simple;b.image.preserveAspect=true;}b.onClick.AddListener(ShowMenu);
 }
 void ShowMenu(){NewScreen("Menu");
  if(menuArt){var art=Make(activeScreen.transform,"Menu Artwork",typeof(Image));var menuImage=art.GetComponent<Image>();menuImage.sprite=menuArt;menuImage.color=Color.white;menuImage.preserveAspect=true;SetRect(art.GetComponent<RectTransform>(),.25f,.23f,.75f,.77f,0,0,0,0);
   AddImageHitButton(art.transform,"Start Quiz Hitbox",new Vector2(.04f,.71f),new Vector2(.96f,.94f),ShowCategories);AddImageHitButton(art.transform,"Instructions Hitbox",new Vector2(.04f,.40f),new Vector2(.96f,.61f),ShowInstructions);AddImageHitButton(art.transform,"Settings Hitbox",new Vector2(.04f,.095f),new Vector2(.96f,.29f),ShowSettings);return;}
  var panel=Card(activeScreen.transform,new Vector2(.5f,.48f),new Vector2(.31f,.27f),new Vector2(.69f,.70f));
  var a=Button(panel.transform,"Start Quiz",30,Green,Color.white,new Vector2(.5f,0),new Vector2(.08f,.68f),new Vector2(.92f,.9f),Vector2.zero,Vector2.zero);a.onClick.AddListener(ShowCategories);
  var b=Button(panel.transform,"Instructions",27,Pale,Ink,new Vector2(.5f,0),new Vector2(.08f,.39f),new Vector2(.92f,.61f),Vector2.zero,Vector2.zero);b.onClick.AddListener(ShowInstructions);
  var c=Button(panel.transform,"Settings",27,Pale,Ink,new Vector2(.5f,0),new Vector2(.08f,.10f),new Vector2(.92f,.32f),Vector2.zero,Vector2.zero);c.onClick.AddListener(ShowSettings);
 }
void ShowInstructions(){NewScreen("Instructions");Text(activeScreen.transform,"How to Play",38,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.25f,.875f),new Vector2(.75f,.94f),Vector2.zero);
  var art=Make(activeScreen.transform,"Instruction Artwork",typeof(Image));var instructionImage=art.GetComponent<Image>();instructionImage.sprite=instructionArt;instructionImage.color=Color.white;instructionImage.preserveAspect=true;SetRect(art.GetComponent<RectTransform>(),.17f,.12f,.83f,.83f,0,0,0,0);
  AddImageHitButton(art.transform,"Got It Hitbox",new Vector2(.35f,.09f),new Vector2(.65f,.21f),ShowMenu);
 }
void ShowCategories(){NewScreen("Categories");var titleBackdrop=Card(activeScreen.transform,new Vector2(.5f,.5f),new Vector2(.26f,.755f),new Vector2(.74f,.875f));titleBackdrop.GetComponent<Image>().color=new Color32(255,249,236,225);Text(activeScreen.transform,"Select a Category",44,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.5f,.815f),new Vector2(.5f,.815f),new Vector2(900,80));
  string[] cats={"Basics","Alphabet","Food & Drinks","Daily Life"};for(int i=0;i<4;i++){int idx=i;float x=.21f+i*.195f;var c=Card(activeScreen.transform,new Vector2(x,.55f),new Vector2(x-.085f,.38f),new Vector2(x+.085f,.69f));
   Text(c.transform,cats[i]+(idx==1?"\n"+Letters.Count(x=>Resources.Load<Texture2D>("Alphabet Signs/"+x)!=null)+" sign images":"\nComing soon"),24,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.05f,.42f),new Vector2(.95f,.75f),Vector2.zero);
   var b=Button(c.transform,idx==1?"Selected":"Locked",19,idx==1?Green:new Color32(224,216,199,255),idx==1?Color.white:Ink,new Vector2(.5f,0),new Vector2(.16f,.1f),new Vector2(.84f,.31f),Vector2.zero,Vector2.zero);b.interactable=idx==1;
  }
  var start=Button(activeScreen.transform,"Start Alphabet Quiz",27,Green,Color.white,new Vector2(.5f,.3f),new Vector2(.37f,.22f),new Vector2(.63f,.31f),Vector2.zero,Vector2.zero);start.onClick.AddListener(StartRound);
 }
 void StartRound(){var available=Letters.Where(x=>Resources.Load<Texture2D>("Alphabet Signs/"+x)!=null).ToArray();deck=available.OrderBy(x=>UnityEngine.Random.value).Take(Mathf.Min(RoundSize,available.Length)).Select(x=>new SignQuestion{id=x,correctAnswer=x,category="Alphabet",signTexture=Resources.Load<Texture2D>("Alphabet Signs/"+x)}).ToList();if(deck.Count==0){Debug.LogError("No alphabet sign images are available.");ShowMenu();return;}deckIndex=0;roundScore=firstTryCount=roundXp=roundCoins=0;ShowQuestion();}
 void ShowQuestion(bool countSeen=true){if(deckIndex>=deck.Count){ShowResults();return;} current=deck[deckIndex].id;answered=false;firstTry=true;attempts=0;var lp=save.progress.Get(current);if(countSeen)lp.seen++;Save();NewScreen("Quiz");
  var counter=Text(activeScreen.transform,(deckIndex+1)+"/"+RoundSize,22,Ink,TextAlignmentOptions.Right,new Vector2(-210,-10),new Vector2(.78f,1),new Vector2(1,1),new Vector2(180,46));
  Text(activeScreen.transform,"* "+roundScore,24,Gold,TextAlignmentOptions.Right,new Vector2(-24,-10),new Vector2(.89f,1),new Vector2(1,1),new Vector2(180,46));
  var prog=Make(activeScreen.transform,"Progress Track",typeof(Image));prog.GetComponent<Image>().color=new Color32(231,219,194,255);SetRect(prog.GetComponent<RectTransform>(),.24f,1,.76f,1,0,-26,0,-42);
  var fill=Make(prog.transform,"Fill",typeof(Image));fill.GetComponent<Image>().color=Green;SetRect(fill.GetComponent<RectTransform>(),0,0,(float)(deckIndex+1)/RoundSize,1,0,0,0,0);
  var card=Card(activeScreen.transform,new Vector2(.35f,.53f),new Vector2(.15f,.19f),new Vector2(.48f,.82f));
  if(deck[deckIndex].signTexture){var img=Make(card.transform,"Sign",typeof(RawImage));img.GetComponent<RawImage>().texture=deck[deckIndex].signTexture;img.GetComponent<RawImage>().color=Color.white;SetRect(img.GetComponent<RectTransform>(),.04f,.04f,.96f,.96f,0,0,0,0);}
  var questionBackdrop=Card(activeScreen.transform,new Vector2(.5f,.5f),new Vector2(.51f,.66f),new Vector2(.96f,.79f));questionBackdrop.GetComponent<Image>().color=new Color32(255,249,236,225);
  Text(activeScreen.transform,"What sign is this?",32,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.53f,.68f),new Vector2(.94f,.77f),Vector2.zero);
  var options=new List<string>{current};while(options.Count<4){var s=Letters[UnityEngine.Random.Range(0,26)];if(!options.Contains(s))options.Add(s);}options=options.OrderBy(x=>UnityEngine.Random.value).ToList();
  for(int i=0;i<4;i++){int n=i;float x=.61f+(i%2)*.20f,y=.49f-(i/2)*.18f;var b=Button(activeScreen.transform,options[i],38,Pale,Ink,new Vector2(x,y),new Vector2(x-.085f,y-.065f),new Vector2(x+.085f,y+.065f),Vector2.zero,Vector2.zero);answerButtons.Add(b);b.onClick.AddListener(()=>Answer(options[n]));}

 }
 void Answer(string guess){if(answered)return;attempts++;if(guess==current){answered=true;var lp=save.progress.Get(current);lp.correct++;if(firstTry){lp.firstTryCorrect++;firstTryCount++;save.progress.totalCorrectFirstTry++;}save.progress.streak++;save.progress.totalQuestions++;roundScore+=10;roundXp+=10;roundCoins+=2;save.progress.xp+=10;save.progress.coins+=2;save.progress.level=1+save.progress.xp/100;
   if(lp.firstTryCorrect>=LearnThreshold&&!lp.learned){lp.learned=true;save.progress.totalSignsLearned++;}Save();ShowFeedback(true);
  }else{firstTry=false;save.progress.streak=0;save.progress.wrongAttempts++;Save();ShowFeedback(false);}}
 void ShowFeedback(bool correct){NewScreen(correct?"Correct":"Wrong");var card=Card(activeScreen.transform,new Vector2(.5f,.52f),new Vector2(.29f,.21f),new Vector2(.71f,.79f));Text(card.transform,correct?"Correct!":"Oops!",48,correct?Green:Rose,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.1f,.68f),new Vector2(.9f,.9f),Vector2.zero);
  var art=Make(card.transform,"Answer Artwork",typeof(Image));art.GetComponent<Image>().sprite=correct?dogArt:catArt;art.GetComponent<Image>().preserveAspect=true;SetRect(art.GetComponent<RectTransform>(),.25f,.4f,.75f,.72f,0,0,0,0);Text(card.transform,correct?"That's right!":"+10 XP for the correct answer\nThe correct answer is '"+current+"'",23,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.06f,.27f),new Vector2(.94f,.4f),Vector2.zero);
  if(correct){Text(card.transform,"* +10",22,Gold,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.2f,.20f),new Vector2(.8f,.29f),Vector2.zero);var b=Button(card.transform,deckIndex==RoundSize-1?"Results":"Next",25,Green,Color.white,new Vector2(.5f,0),new Vector2(.18f,.07f),new Vector2(.82f,.22f),Vector2.zero,Vector2.zero);b.onClick.AddListener(()=>{deckIndex++;ShowQuestion();});}
  else {var b=Button(card.transform,"Try Again",25,Rose,Color.white,new Vector2(.5f,0),new Vector2(.18f,.07f),new Vector2(.82f,.22f),Vector2.zero,Vector2.zero);b.onClick.AddListener(()=>ShowQuestion(false));}
  
 }
 void ShowExit(){if(overlay)return;overlay=Make(root,"Exit Confirmation",typeof(Image));overlay.GetComponent<Image>().color=new Color(0,0,0,.45f);Stretch(overlay.GetComponent<RectTransform>());var c=Card(overlay.transform,new Vector2(.5f,.5f),new Vector2(.29f,.34f),new Vector2(.71f,.66f));Text(c.transform,"Exit to Main Menu?\nYour progress will be saved!",30,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.06f,.48f),new Vector2(.94f,.84f),Vector2.zero);var cancel=Button(c.transform,"Cancel",22,Pale,Ink,new Vector2(0,0),new Vector2(.08f,.12f),new Vector2(.46f,.34f),Vector2.zero,Vector2.zero);cancel.onClick.AddListener(CloseExit);var yes=Button(c.transform,"Yes",22,Green,Color.white,new Vector2(1,0),new Vector2(.54f,.12f),new Vector2(.92f,.34f),Vector2.zero,Vector2.zero);yes.onClick.AddListener(()=>{Save();Destroy(overlay);overlay=null;ShowMenu();});}
 void CloseExit(){if(overlay){Destroy(overlay);overlay=null;}}
 void ShowResults(){NewScreen("Result");var c=Card(activeScreen.transform,new Vector2(.5f,.53f),new Vector2(.28f,.21f),new Vector2(.72f,.81f));Text(c.transform,"Round Complete!",46,Green,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.1f,.76f),new Vector2(.9f,.92f),Vector2.zero);Text(c.transform,"Score  "+roundScore+"\nCorrect first try  "+firstTryCount+"/10\nXP earned  "+roundXp+"\nCoins earned  "+roundCoins,30,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.1f,.35f),new Vector2(.9f,.72f),Vector2.zero);
  var b=Button(c.transform,"Play Again",24,Green,Color.white,new Vector2(.5f,0),new Vector2(.52f,.09f),new Vector2(.92f,.25f),Vector2.zero,Vector2.zero);b.onClick.AddListener(StartRound);var m=Button(c.transform,"Main Menu",24,Pale,Ink,new Vector2(.5f,0),new Vector2(.08f,.09f),new Vector2(.48f,.25f),Vector2.zero,Vector2.zero);m.onClick.AddListener(ShowMenu);
 }
 void ShowProgress(){NewScreen("Progress");Text(activeScreen.transform,"Progress / Profile",45,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.5f,.84f),new Vector2(.5f,.84f),new Vector2(1000,75));var c=Card(activeScreen.transform,new Vector2(.5f,.51f),new Vector2(.22f,.19f),new Vector2(.78f,.78f));
  var p=save.progress;Text(c.transform,p.playerName+"     Level "+p.level+"\nXP  "+p.xp+" / "+(p.level*100)+"        Streak  "+p.streak+"\nSigns learned  "+p.totalSignsLearned+" / 26        Coins  "+p.coins+"        Gems  "+p.gems,26,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.05f,.78f),new Vector2(.95f,.95f),Vector2.zero);
  var bar=Make(c.transform,"XP Track",typeof(Image));bar.GetComponent<Image>().color=new Color32(231,219,194,255);SetRect(bar.GetComponent<RectTransform>(),.1f,.70f,.9f,.74f,0,0,0,0);var fill=Make(bar.transform,"XP Fill",typeof(Image));fill.GetComponent<Image>().color=Green;SetRect(fill.GetComponent<RectTransform>(),0,0,Mathf.Clamp01((float)(p.xp%100)/100),1,0,0,0,0);
  string[] names={"Basics","Alphabet","Food & Drinks","Daily Life"};for(int i=0;i<names.Length;i++){string label=names[i];float y=.58f-i*.12f;int count=label=="Alphabet"?p.letters.Count(x=>x.learned):0;Text(c.transform,label+(label=="Alphabet"?"   "+count+"/26":"   0"),22,Ink,TextAlignmentOptions.Left,new Vector2(45,0),new Vector2(.05f,y-.035f),new Vector2(.95f,y+.035f),Vector2.zero);var track=Make(c.transform,label+" Track",typeof(Image));track.GetComponent<Image>().color=new Color32(231,219,194,255);SetRect(track.GetComponent<RectTransform>(),.34f,y-.018f,.88f,y+.018f,0,0,0,0);var f=Make(track.transform,"Fill",typeof(Image));f.GetComponent<Image>().color=label=="Alphabet"?Green:new Color32(204,198,182,255);SetRect(f.GetComponent<RectTransform>(),0,0,label=="Alphabet"?count/26f:0,1,0,0,0,0);}
  
 }
 void ShowSettings(){NewScreen("Settings");Text(activeScreen.transform,"Settings",46,Ink,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.5f,.8f),new Vector2(.5f,.8f),new Vector2(900,70));var c=Card(activeScreen.transform,new Vector2(.5f,.5f),new Vector2(.28f,.25f),new Vector2(.72f,.74f));
  var master=Slider(c.transform,"Master Volume",save.settings.masterVolume);master.onValueChanged.AddListener(v=>{save.settings.masterVolume=v;AudioListener.volume=v;Save();});var sfx=Slider(c.transform,"SFX Volume",save.settings.sfxVolume);sfx.onValueChanged.AddListener(v=>{save.settings.sfxVolume=v;Save();});
  var full=Button(c.transform,save.settings.fullscreen?"Fullscreen: On":"Fullscreen: Off",22,Pale,Ink,new Vector2(.5f,.25f),new Vector2(.12f,.34f),new Vector2(.88f,.49f),Vector2.zero,Vector2.zero);full.onClick.AddListener(()=>{save.settings.fullscreen=!save.settings.fullscreen;Screen.fullScreen=save.settings.fullscreen;Save();ShowSettings();});
  resolutions=Screen.resolutions;
  var dd=BuildResolutionDropdown(c.transform);
  dd.value=Mathf.Clamp(save.settings.resolutionIndex,0,Mathf.Max(0,dd.options.Count-1));
  dd.onValueChanged.AddListener(i=>{save.settings.resolutionIndex=i;if(i>=0&&i<resolutions.Length)Screen.SetResolution(resolutions[i].width,resolutions[i].height,Screen.fullScreen);Save();});
  var back=Button(c.transform,"Done",24,Green,Color.white,new Vector2(.5f,0),new Vector2(.28f,.08f),new Vector2(.72f,.20f),Vector2.zero,Vector2.zero);back.onClick.AddListener(ShowMenu);
 }
 TMP_Dropdown BuildResolutionDropdown(Transform parent){
  var go=Make(parent,"Resolution Dropdown",typeof(TMP_Dropdown));
  var img=go.AddComponent<Image>();img.color=Color.white;
  SetRect(go.GetComponent<RectTransform>(),.12f,.25f,.88f,.35f,0,0,0,0);
  var caption=Make(go.transform,"Caption",typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
  caption.font=font;caption.fontSize=18;caption.color=Ink;caption.alignment=TextAlignmentOptions.Left;
  SetRect(caption.rectTransform,.06f,.05f,.94f,.95f,0,0,0,0);
  var template=Make(go.transform,"Template",typeof(Image));template.GetComponent<Image>().color=Color.white;
  var tr=template.GetComponent<RectTransform>();tr.anchorMin=new Vector2(0,1);tr.anchorMax=new Vector2(1,1);tr.pivot=new Vector2(.5f,1);tr.sizeDelta=new Vector2(0,280);
  var scroll=template.AddComponent<ScrollRect>();scroll.horizontal=false;
  var viewport=Make(template.transform,"Viewport",typeof(Image));viewport.GetComponent<Image>().color=Color.white;viewport.AddComponent<Mask>().showMaskGraphic=false;Stretch(viewport.GetComponent<RectTransform>());
  var content=Make(viewport.transform,"Content",typeof(RectTransform));var cr=content.GetComponent<RectTransform>();cr.anchorMin=new Vector2(0,1);cr.anchorMax=new Vector2(1,1);cr.pivot=new Vector2(.5f,1);
  var layout=content.AddComponent<VerticalLayoutGroup>();layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childControlWidth=true;
  var fitter=content.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
  scroll.viewport=viewport.GetComponent<RectTransform>();scroll.content=cr;
  var item=Make(content.transform,"Item",typeof(Toggle));item.GetComponent<RectTransform>().sizeDelta=new Vector2(0,40);
  var itemImage=item.AddComponent<Image>();itemImage.color=new Color32(246,240,228,255);
  var check=Make(item.transform,"Item Checkmark",typeof(Image));check.GetComponent<Image>().color=Green;SetRect(check.GetComponent<RectTransform>(),.02f,.2f,.09f,.8f,0,0,0,0);
  var label=Make(item.transform,"Item Label",typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();label.font=font;label.fontSize=18;label.color=Ink;label.alignment=TextAlignmentOptions.Left;SetRect(label.rectTransform,.13f,.05f,.95f,.95f,0,0,0,0);
  var toggle=item.GetComponent<Toggle>();toggle.targetGraphic=itemImage;toggle.graphic=check.GetComponent<Image>();
  var dd=go.GetComponent<TMP_Dropdown>();dd.targetGraphic=img;dd.captionText=caption;dd.template=tr;dd.itemText=label;
  dd.options=resolutions.Select(r=>new TMP_Dropdown.OptionData(r.width+" x "+r.height)).ToList();
  template.SetActive(false);
  return dd;
 }
 GameObject Card(Transform parent,Vector2 pivot,Vector2 min,Vector2 max){var g=Make(parent,"Card",typeof(Image));var image=g.GetComponent<Image>();image.color=new Color32(255,255,255,248);if(buttonShape){image.sprite=buttonShape;image.type=Image.Type.Sliced;}var shadow=g.AddComponent<Shadow>();shadow.effectColor=new Color(0.24f,0.17f,0.10f,.16f);shadow.effectDistance=new Vector2(0,-5);var outline=g.AddComponent<Outline>();outline.effectColor=new Color32(235,220,193,190);outline.effectDistance=new Vector2(1,-1);SetRect(g.GetComponent<RectTransform>(),min.x,min.y,max.x,max.y,0,0,0,0);return g;}
 GameObject Make(Transform parent,string name,Type component){var go=component==typeof(RectTransform)?new GameObject(name,typeof(RectTransform)):new GameObject(name,typeof(RectTransform),component);go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.localScale=Vector3.one;return go;}
 void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;}
 void SetRect(RectTransform r,float x0,float y0,float x1,float y1,float l,float b,float rr,float t){r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=new Vector2(l,b);r.offsetMax=new Vector2(rr,t);r.localScale=Vector3.one;}
 TextMeshProUGUI Text(Transform p,string s,float size,Color color,TextAlignmentOptions align,Vector2 pivot,Vector2 min,Vector2 max,Vector2 sizeDelta){var g=Make(p,"Text",typeof(TextMeshProUGUI));var t=g.GetComponent<TextMeshProUGUI>();t.text=s;t.font=font;t.fontSize=size;t.color=color;t.alignment=align;t.textWrappingMode=TextWrappingModes.Normal;SetRect(g.GetComponent<RectTransform>(),min.x,min.y,max.x,max.y,min==max?-sizeDelta.x*.5f:0,min==max?-sizeDelta.y*.5f:0,min==max?sizeDelta.x*.5f:0,min==max?sizeDelta.y*.5f:0);return t;}
 Sprite CreateButtonShape(){const int size=64;const float radius=16f;var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);tex.name="SignPop Rounded Button";tex.filterMode=FilterMode.Bilinear;var pixels=new Color32[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++){float dx=Mathf.Max(radius-x-.5f,0,x+.5f-(size-radius));float dy=Mathf.Max(radius-y-.5f,0,y+.5f-(size-radius));float d=Mathf.Sqrt(dx*dx+dy*dy);byte a=(byte)Mathf.RoundToInt(Mathf.Clamp01(radius+.5f-d)*255);pixels[y*size+x]=new Color32(255,255,255,a);}tex.SetPixels32(pixels);tex.Apply();return Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(14,14,14,14));}
 void AddImageHitButton(Transform parent,string name,Vector2 min,Vector2 max,UnityEngine.Events.UnityAction action){var go=Make(parent,name,typeof(Image));var image=go.GetComponent<Image>();image.color=Color.white;image.raycastTarget=true;SetRect(go.GetComponent<RectTransform>(),min.x,min.y,max.x,max.y,0,0,0,0);var button=go.AddComponent<Button>();button.targetGraphic=image;var cb=button.colors;cb.normalColor=new Color(1,1,1,0);cb.highlightedColor=new Color(1,1,1,.16f);cb.pressedColor=new Color(1,1,1,.24f);button.colors=cb;if(action!=null)button.onClick.AddListener(action);}
Button Button(Transform p,string label,float fs,Color bg,Color fg,Vector2 pivot,Vector2 min,Vector2 max,Vector2 deltaMin,Vector2 deltaMax){var g=Make(p,label,typeof(Image));var im=g.GetComponent<Image>();im.color=bg;im.sprite=buttonShape;im.type=Image.Type.Sliced;var b=g.AddComponent<Button>();b.targetGraphic=im;ColorBlock cb=b.colors;cb.normalColor=Color.white;cb.highlightedColor=new Color32(232,246,227,255);cb.pressedColor=new Color32(187,224,190,255);cb.selectedColor=cb.highlightedColor;b.colors=cb;SetRect(g.GetComponent<RectTransform>(),min.x,min.y,max.x,max.y,deltaMin.x,deltaMin.y,deltaMax.x,deltaMax.y);
  var t=Text(g.transform,label,fs,fg,TextAlignmentOptions.Center,Vector2.zero,new Vector2(.03f,.03f),new Vector2(.97f,.97f),Vector2.zero);t.raycastTarget=false;return b;}
 Slider Slider(Transform p,string label,float value){float y=label=="Master Volume"?.61f:.43f;Text(p,label,21,Ink,TextAlignmentOptions.Left,Vector2.zero,new Vector2(.12f,y+.07f),new Vector2(.88f,y+.17f),Vector2.zero);var g=Make(p,label+" Slider",typeof(Slider));SetRect(g.GetComponent<RectTransform>(),.12f,y,.88f,y+.055f,0,0,0,0);var bg=Make(g.transform,"Background",typeof(Image));bg.GetComponent<Image>().color=new Color32(231,219,194,255);Stretch(bg.GetComponent<RectTransform>());var fill=Make(g.transform,"Fill",typeof(Image));fill.GetComponent<Image>().color=Green;Stretch(fill.GetComponent<RectTransform>());fill.GetComponent<Image>().type=Image.Type.Filled;fill.GetComponent<Image>().fillMethod=Image.FillMethod.Horizontal;var area=Make(g.transform,"Fill Area",typeof(RectTransform));Stretch(area.GetComponent<RectTransform>());var h=Make(g.transform,"Handle",typeof(Image));h.GetComponent<Image>().color=Color.white;var hr=h.GetComponent<RectTransform>();hr.sizeDelta=new Vector2(24,24);hr.SetParent(g.transform,false);var sl=g.GetComponent<Slider>();sl.fillRect=fill.GetComponent<RectTransform>();sl.handleRect=hr;sl.targetGraphic=h.GetComponent<Image>();sl.minValue=0;sl.maxValue=1;sl.value=value;return sl;}
}