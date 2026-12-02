using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections;
using System.IO;
using System.Reflection;
[InitializeOnLoad]
public static class GlossyFloorReflectionChecks {
 const string Pending="Glossy.Reflection.Checks";
 static GlossyFloorReflectionChecks(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);var runner=new GameObject("GlossyChecks");Object.DontDestroyOnLoad(runner);runner.AddComponent<PieceAnimationManager>().StartCoroutine(Guard());}};}
 public static void Inspect(){EditorSceneManager.OpenScene("Assets/Scenes/EventScene.unity");var c=Object.FindFirstObjectByType<EventSceneController>(FindObjectsInactive.Include);typeof(EventSceneController).GetField("eventSceneData",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(c,AssetDatabase.LoadAssetAtPath<EventSceneData>("Assets/Devorya/Data/Event/EventScene/PieceSetting.asset"));SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
 public static void CandidatesOnly(){SessionState.SetBool("Glossy.CandidatesOnly",true);Inspect();}
 public static void Visual(){SessionState.SetBool("Glossy.Visual",true);Inspect();}
 static IEnumerator Guard(){var routine=RunChecks();while(true){bool more;try{more=routine.MoveNext();}catch(System.Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);yield break;}if(!more)yield break;yield return routine.Current;}}
 static int passed;
 static void Check(bool value,string name){if(!value)throw new System.Exception("GLOSSY_FAIL "+name);passed++;Debug.Log("GLOSSY_PASS "+name);}
 static IEnumerator RunChecks(){
 yield return new WaitForSecondsRealtime(15);
 var surface=Object.FindFirstObjectByType<GlossyFloorReflection>();var cam=Camera.main;
 float savedDown=surface.tileDownwardOffset;Vector2 savedPieceOffset=surface.pieceReflectionOffset;
 surface.tileDownwardOffset=.025f;surface.pieceReflectionOffset=new Vector2(0,.08f);
 Check(surface&&surface.reflectionMaterial&&surface.receiverRoot,"Serialized floor connection");
 Check(!ShaderUtil.ShaderHasError(surface.reflectionMaterial.shader),"Shader compilation");
 var f=Object.FindFirstObjectByType<EventSceneFormationBoardController>();Check(f&&f.IsFormationOpen,"Actual PieceSetting open");
 if(SessionState.GetBool("Glossy.CandidatesOnly",false)){SessionState.SetBool("Glossy.CandidatesOnly",false);surface.tileDownwardOffset=savedDown;surface.pieceReflectionOffset=savedPieceOffset;surface.RefreshNow();var routine=CheckCandidates(surface,cam,f);while(routine.MoveNext())yield return routine.Current;Debug.Log("GLOSSY_CANDIDATES_DONE PASS="+passed);EditorApplication.Exit(0);yield break;}
 var tiles=new SpriteRenderer[10];var mats=new Material[10];var positions=new Vector3[10];
 for(int y=0;y<2;y++)for(int x=0;x<5;x++){int i=y*5+x;tiles[i]=f.BoardManager.GetTile(x,y).GetComponent<SpriteRenderer>();mats[i]=tiles[i].sharedMaterial;positions[i]=tiles[i].transform.position;Check(!tiles[i].GetComponent<GlossyFloorReflection>(),"Battle tile excluded "+i);}
 CheckTileCopyStages(surface,cam,tiles);
 surface.Invalidate();surface.RefreshNow();Check(surface.ReceiverCount==1600,"1600 white floor receivers");Check(surface.ActiveProxyCount>0,"Live piece reflections");
 int originalCount=surface.ActiveProxyCount;
 surface.includeBoardTiles=false;surface.Invalidate();surface.RefreshNow();Check(originalCount-surface.ActiveProxyCount==10,"Ten board tiles reflected as sources");Capture(cam,"PiecesOnly");
 surface.includeBoardTiles=true;surface.Invalidate();surface.RefreshNow();Check(surface.ActiveProxyCount==originalCount,"Tile reflection restored");
 Time.timeScale=0;
 Check(surface.pieceReflectionOffset==new Vector2(0,.08f)&&Mathf.Approximately(surface.tileDownwardOffset,.025f),"Tuned settings loaded from Scene");surface.pieceReflectionOffset=Vector2.zero;surface.tileDownwardOffset=.035f;surface.RefreshNow();Capture(cam,"Before_Tuning");surface.pieceReflectionOffset=new Vector2(0,.08f);surface.tileDownwardOffset=.025f;surface.RefreshNow();
 Capture(cam,"Tuned");CheckOffsetRouting(surface,tiles[0].transform);
 var offsets=surface.globalReflectionOffset;surface.globalReflectionOffset=new Vector2(.15f,.1f);surface.RefreshNow();Capture(cam,"Global_Offset");surface.globalReflectionOffset=offsets;
 surface.tileReflectionOffset=new Vector2(.1f,-.025f);surface.RefreshNow();Capture(cam,"Tile_Offset_And_Mask");surface.tileReflectionOffset=Vector2.zero;
 var selected=Object.FindFirstObjectByType<Piece>();var sourcePosition=selected.transform.position;
 surface.individualReflectionOffsets=new[]{new GlossyFloorReflection.IndividualOffset{target=selected.transform,individualReflectionOffset=new Vector2(.2f,0)}};
 surface.RefreshNow();Capture(cam,"Individual_Offset");Check(selected.transform.position==sourcePosition,"Individual offset leaves source transform unchanged");surface.individualReflectionOffsets=new GlossyFloorReflection.IndividualOffset[0];surface.RefreshNow();

 surface.enableReflection=false;surface.RefreshNow();Capture(cam,"00_Before");
 surface.enableReflection=true;surface.useMaterialAppearance=false;
 foreach(float strength in new[]{.3f,.5f,.6f,.7f,.8f}){surface.reflectionStrength=strength;surface.RefreshNow();Capture(cam,"Floor_"+strength.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture));}
 surface.reflectionStrength=.6f;surface.RefreshNow();
 Capture(cam,"Blur_ON");float pb=surface.pieceBlurStrength,tb=surface.tileBlurStrength;
 surface.pieceBlurStrength=surface.tileBlurStrength=0;surface.RefreshNow();Capture(cam,"Blur_OFF");
 surface.pieceBlurStrength=pb;surface.tileBlurStrength=tb;surface.RefreshNow();
 int tileCount=0,pieceCount=0;
 foreach(var proxy in surface.GetComponentsInChildren<MeshRenderer>())if(proxy.enabled&&proxy.gameObject.activeInHierarchy&&proxy.name=="GlossyReflectionProxy"){var block=new MaterialPropertyBlock();proxy.GetPropertyBlock(block,0);bool tile=block.GetFloat("_TileMode")>.5f;if(tile){tileCount++;Check(block.GetVector("_ReflectionTransform").w==1,"Tile orientation unchanged");Check(block.GetVector("_ReflectionTransform").y<=0,"Tile shifted downward");Check(block.GetFloat("_SideMask")==0,"No V-shaped tile clipping parameter");}else pieceCount++;}
 Check(tileCount==10&&pieceCount>0,"Independent tile and piece shader paths");
 surface.includePieces=false;surface.Invalidate();surface.RefreshNow();Capture(cam,"TilesOnly");Check(surface.ActiveProxyCount==10,"Only ten tile sources");surface.includePieces=true;surface.Invalidate();surface.RefreshNow();

 foreach(var r in surface.GetComponentsInChildren<MeshRenderer>())Check(SortingLayer.GetLayerValueFromID(r.sortingLayerID)<SortingLayer.GetLayerValueFromID(tiles[0].sortingLayerID),"Reflection behind battle tiles");
 var p=Object.FindFirstObjectByType<Piece>();var old=p.transform.position;
 p.transform.position+=Vector3.right*.35f;surface.RefreshNow();Capture(cam,"Movement");p.transform.position=old;surface.RefreshNow();
 float size=cam.orthographicSize;var cameraPosition=cam.transform.position;cam.orthographicSize=size*.75f;cam.transform.position+=Vector3.down*.25f;surface.RefreshNow();Capture(cam,"Zoom");Capture(cam,"Piece_Closeup");surface.includePieces=false;surface.Invalidate();surface.RefreshNow();Capture(cam,"Tile_Closeup");surface.includePieces=true;surface.Invalidate();surface.RefreshNow();cam.orthographicSize=size;cam.transform.position=cameraPosition;
 var temp=new GameObject("ReflectionSpriteCheck");var sprite=temp.AddComponent<SpriteRenderer>();sprite.sprite=surface.receiverSprite;temp.transform.position=old+Vector3.down;surface.includeObjects=new[]{new GlossyFloorReflection.ReflectionObject{renderer=sprite}};surface.Invalidate();surface.RefreshNow();Check(surface.ActiveProxyCount==originalCount+1,"Sprite spawn inclusion");
 surface.excludeObjects=new Renderer[]{sprite};surface.RefreshNow();Check(surface.ActiveProxyCount==originalCount,"Exclude renderer");surface.excludeObjects=new Renderer[0];
 Object.Destroy(temp);yield return null;surface.Invalidate();surface.RefreshNow();Check(surface.ActiveProxyCount==originalCount,"Destroyed source cleanup");surface.includeObjects=new GlossyFloorReflection.ReflectionObject[0];
 surface.targetLayers=0;surface.RefreshNow();Check(surface.ActiveProxyCount==0,"Layer filter");surface.targetLayers=~0;surface.Invalidate();surface.RefreshNow();Check(surface.ActiveProxyCount==originalCount,"Layer restore");
 surface.enableReflection=false;surface.RefreshNow();Check(surface.ActiveProxyCount==0,"Disable reflection");surface.enableReflection=true;surface.RefreshNow();
 for(int i=0;i<10;i++)Check(tiles[i].sharedMaterial==mats[i]&&tiles[i].transform.position==positions[i],"Battle tile material and position preserved "+i);
 var watch=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<200;i++)surface.RefreshNow();watch.Stop();Debug.Log("GLOSSY_PERF refresh average ms="+(watch.Elapsed.TotalMilliseconds/200)+" draws="+surface.ActiveDrawCount+" receivers="+surface.ReceiverCount);
 Time.timeScale=1;yield return new WaitForSecondsRealtime(.5f);surface.RefreshNow();Capture(cam,"Final_0.6");
 surface.tileDownwardOffset=savedDown;surface.pieceReflectionOffset=savedPieceOffset;
 var candidateChecks=CheckCandidates(surface,cam,f);while(candidateChecks.MoveNext())yield return candidateChecks.Current;
 Debug.Log("GLOSSY_DONE PASS="+passed);
 if(SessionState.GetBool("Glossy.Visual",false)){
 SessionState.SetBool("Glossy.Visual",false);
 var moving=Object.FindFirstObjectByType<Piece>();var start=moving.transform.position;
 for(int frame=0;frame<24;frame++){moving.transform.position=start+Vector3.right*(Mathf.Sin(frame/23f*Mathf.PI*2)*.45f);yield return new WaitForSecondsRealtime(.05f);Capture(cam,"Motion_"+frame.ToString("D2"));}
 moving.transform.position=start;yield return null;
 var gameType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");EditorWindow.GetWindow(gameType).Focus();
 Selection.activeGameObject=surface.gameObject;
 yield return new WaitForSecondsRealtime(1);
 ScreenCapture.CaptureScreenshot("Reports/GlossyFloorReflection/FullTile/GameView.png");Debug.Log("GLOSSY_VISUAL_READY");
 yield return new WaitForSecondsRealtime(180);
 }
 EditorApplication.Exit(0);
 }

 static IEnumerator CheckCandidates(GlossyFloorReflection s,Camera cam,EventSceneFormationBoardController f){
  if(!RunStateManager.Instance.HasPlayerPieceRuntimeData){
   var roster=new System.Collections.Generic.List<PlayerPieceRuntimeData>();
   for(int y=0;y<2;y++)for(int x=0;x<5;x++){var piece=f.RecompositionPieceManager.GetPieceAt(x,y);if(piece)roster.Add(PlayerPieceRuntimeData.FromPiece(piece));}
   Check(roster.Count>0,"Runtime roster fixture from editor formation");f.CloseFormationBoard();RunStateManager.Instance.SavePlayerPieces(roster);Check(f.OpenFormationBoard(),"Open real runtime formation fixture");yield return new WaitForSecondsRealtime(6);s.Invalidate();s.RefreshNow();
  }
  int baseline= s.ActiveProxyCount;
  Piece chosen=null;
  foreach(var p in f.RecompositionPieceManager.GetComponentsInChildren<Piece>())if(p.Team==PieceTeam.Player&&p.PieceType==PieceType.Pawn){chosen=p;break;}
  if(!chosen)foreach(var p in Object.FindObjectsByType<Piece>(FindObjectsSortMode.None))if(p.Team==PieceTeam.Player&&p.PieceType==PieceType.Pawn&&p.transform.IsChildOf(s.targetRoot)){chosen=p;break;}
  Check(chosen!=null,"Candidate test formation pawn");
  var run=RunStateManager.Instance;var saved=new System.Collections.Generic.List<PieceData>(run.GetAbsorbedPieces());
  run.ClearAbsorbedPieces();foreach(var path in new[]{"Assets/Devorya/Data/Piece/PieceData_Jellu/PieceData_Jellu Pawn.asset","Assets/Devorya/Data/Piece/Tower.asset"}){var data=AssetDatabase.LoadAssetAtPath<PieceData>(path);Check(data&&data.pieceType==chosen.PieceType,"Real candidate fixture data");run.RegisterAbsorbedPiece(data);}
  f.SelectFormationTile(chosen.CurrentTile);yield return new WaitForSecondsRealtime(3);
  var c=f.GetComponent<EventSceneRecompositionCandidateController>();
  Check(c&&c.Candidates.Count>=2,"Multiple real recomposition candidates");
  Check(c.ReflectionSourceRoot&&!c.ReflectionSourceRoot.IsChildOf(s.targetRoot),"Runtime candidates outside FormationBoardRoot");
  // Reproduce the old root filter without modifying the scene or source objects.
  s.Invalidate();s.RefreshNow();int withCandidates=s.ActiveProxyCount;
  Check(withCandidates>=baseline+c.Candidates.Count*2,"Candidate piece and tile proxies included");
  var entries=(IEnumerable)typeof(GlossyFloorReflection).GetField("entries",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(s);
  var seen=new System.Collections.Generic.HashSet<Renderer>();int candidateTiles=0,candidatePieces=0;
  foreach(var e in entries){var type=e.GetType();var r=(Renderer)type.GetField("source").GetValue(e);Check(seen.Add(r),"Unique reflection renderer");if(!r.transform.IsChildOf(c.ReflectionSourceRoot))continue;
   var proxy=(MeshRenderer)type.GetField("proxy").GetValue(e);if(!r.enabled||!r.gameObject.activeInHierarchy){Check(!proxy.enabled,"Inactive candidate source is not drawn");continue;}Check(proxy.enabled,"Candidate proxy visible");
   if((bool)type.GetField("tile").GetValue(e)){candidateTiles++;var mask=(MeshRenderer)type.GetField("mask").GetValue(e);Check(mask&&mask.enabled,"Candidate full alpha stencil active");var a=new MaterialPropertyBlock();var b=new MaterialPropertyBlock();proxy.GetPropertyBlock(a,0);mask.GetPropertyBlock(b,0);Check(a.GetVector("_ReflectionTransform")==b.GetVector("_ReflectionTransform"),"Candidate mask offset matches tile");Check(a.GetVector("_ReflectionTransform").w==1,"Candidate tile not flipped");}
   else{candidatePieces++;Check(r is SpriteRenderer||r.GetComponent<Spine.Unity.SkeletonRenderer>(),"Candidate body renderer only");}
  }
  Check(candidateTiles==c.Candidates.Count&&candidatePieces==c.Candidates.Count,"Exactly candidate bodies and tiles; no UI");
  Capture(cam,"Candidates_After");
  // Hide only candidate proxies to reproduce the pre-fix visual result.
  foreach(var e in entries){var type=e.GetType();var r=(Renderer)type.GetField("source").GetValue(e);if(r.transform.IsChildOf(c.ReflectionSourceRoot))((MeshRenderer)type.GetField("proxy").GetValue(e)).gameObject.SetActive(false);}
  Capture(cam,"Candidates_Before");
  foreach(var e in entries)((MeshRenderer)e.GetType().GetField("proxy").GetValue(e)).gameObject.SetActive(true);
  float down=s.tileDownwardOffset;s.tileDownwardOffset=.7f;s.RefreshNow();Capture(cam,"Candidates_FullTile_Diagnostic");s.tileDownwardOffset=down;s.RefreshNow();
  var root=c.ReflectionSourceRoot;var position=root.position;root.position+=Vector3.right*.25f;s.RefreshNow();Capture(cam,"Candidates_Moved");root.position=position;
  root.gameObject.SetActive(false);s.RefreshNow();Check(s.ActiveProxyCount==baseline,"Disabled candidates have no ghost reflections");root.gameObject.SetActive(true);s.Invalidate();s.RefreshNow();Check(s.ActiveProxyCount==withCandidates,"Candidates reactivated");
  c.ClearCandidates();yield return null;s.Invalidate();s.RefreshNow();Check(s.ActiveProxyCount==baseline,"Deleted candidates cleaned up");
  c.Show(chosen,f.BoardManager,f.RecompositionPieceManager);yield return new WaitForSecondsRealtime(3);s.Invalidate();s.RefreshNow();Check(s.ActiveProxyCount==withCandidates,"Candidates regenerated without duplicates");
  Capture(cam,"Candidates_Final");
  var gt=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");EditorWindow.GetWindow(gt).Focus();yield return new WaitForSecondsRealtime(1);ScreenCapture.CaptureScreenshot("Reports/GlossyFloorReflection/FullTile/Candidates_GameView.png");yield return new WaitForSecondsRealtime(.5f);
  EventSceneRecompositionCandidateController.Candidate selected=null;foreach(var candidate in c.Candidates)if(candidate.Data.name.Contains("Jellu"))selected=candidate;
  Check(selected!=null&&c.SelectCandidateTile(selected.Tile),"Candidate tile selection accepted");yield return new WaitForSecondsRealtime(2);
  Check(c.SelectedCandidate==selected&&c.CanConfirm,"Recomposition button enabled after selection");
  Check(c.TryConfirmSelection(),"Actual recomposition started");
  float timeout=Time.realtimeSinceStartup+30;while(c.IsProcessing&&Time.realtimeSinceStartup<timeout)yield return null;
  Check(!c.IsProcessing&&c.LastExecutionResult=="Committed","Actual recomposition committed");
  yield return new WaitForSecondsRealtime(2);s.Invalidate();s.RefreshNow();
  Check(chosen.CurrentPieceData==selected.Data,"Recomposition changed actual piece data");
  Check(s.ActiveProxyCount>0,"Reflections alive after visual replacement");Capture(cam,"Candidates_AfterRecomposition");
  f.CloseFormationBoard();yield return null;s.RefreshNow();Check(s.ActiveProxyCount==0,"PieceSetting exit hides all reflections");
  yield return new WaitForSecondsRealtime(4);
  UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene,UnityEngine.SceneManagement.LoadSceneMode> prepare=(scene,mode)=>{if(scene.name=="EventScene"){var controller=Object.FindFirstObjectByType<EventSceneController>(FindObjectsInactive.Include);typeof(EventSceneController).GetField("eventSceneData",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(controller,AssetDatabase.LoadAssetAtPath<EventSceneData>("Assets/Devorya/Data/Event/EventScene/PieceSetting.asset"));}};
  UnityEngine.SceneManagement.SceneManager.sceneLoaded+=prepare;
  EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/EventScene.unity",new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
  yield return new WaitForSecondsRealtime(15);UnityEngine.SceneManagement.SceneManager.sceneLoaded-=prepare;
  s=Object.FindFirstObjectByType<GlossyFloorReflection>();f=Object.FindFirstObjectByType<EventSceneFormationBoardController>();
  Check(s&&f&&f.IsFormationOpen,"PieceSetting real scene reentry");s.Invalidate();s.RefreshNow();Check(s.ActiveProxyCount==baseline,"Reentry contains only formation sources");
  run.ClearAbsorbedPieces();foreach(var data in saved)run.RegisterAbsorbedPiece(data);
 }
 static void CheckTileCopyStages(GlossyFloorReflection s,Camera cam,SpriteRenderer[] tiles){
  var excluded=s.excludeObjects;var tileOffset=s.tileReflectionOffset;float strength=s.tileReflectionStrength,blur=s.tileBlurStrength,fade=s.tileFadeStrength;bool pieces=s.includePieces;
  s.includePieces=false;s.tileReflectionStrength=.8f;s.tileBlurStrength=0;s.tileFadeStrength=0;
  for(int target=0;target<2;target++){
   var list=new System.Collections.Generic.List<Renderer>();foreach(var t in tiles)if(t!=tiles[target])list.Add(t);s.excludeObjects=list.ToArray();
   s.tileReflectionOffset=new Vector2(-1.3f,-.7f);s.Invalidate();s.RefreshNow();Check(s.ActiveProxyCount==1,"Single whole tile source "+target);Capture(cam,"Stage1_LargeOffset_"+target);Debug.Log("FULL_TILE_SPRITE "+tiles[target].sprite.name);
   foreach(float down in new[]{-.08f,-.04f,0f}){s.tileReflectionOffset=new Vector2(0,down);s.RefreshNow();Capture(cam,"Stage2_UnderOriginal_"+target+"_"+down.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture));}
  }
  s.excludeObjects=excluded;s.tileReflectionOffset=tileOffset;s.tileReflectionStrength=strength;s.tileBlurStrength=blur;s.tileFadeStrength=fade;s.Invalidate();s.RefreshNow();Check(s.ActiveProxyCount==10,"All ten whole tile copies");Capture(cam,"Stage3_AllTiles");
  s.includePieces=pieces;s.Invalidate();s.RefreshNow();Capture(cam,"Stage4_WithPieces");
 }
 static MaterialPropertyBlock Block(Renderer r){var b=new MaterialPropertyBlock();r.GetPropertyBlock(b,0);return b;}
 static void CheckOffsetRouting(GlossyFloorReflection surface,Transform singleTile){
  var list=new System.Collections.Generic.List<MeshRenderer>();foreach(var r in surface.GetComponentsInChildren<MeshRenderer>())if(r.name=="GlossyReflectionProxy"&&r.enabled&&r.gameObject.activeInHierarchy)list.Add(r);
  var before=new Vector4[list.Count];for(int i=0;i<list.Count;i++)before[i]=Block(list[i]).GetVector("_ReflectionTransform");
  Vector2 global=surface.globalReflectionOffset,piece=surface.pieceReflectionOffset,tile=surface.tileReflectionOffset;
  var individual=surface.individualReflectionOffsets;
  for(int mode=0;mode<4;mode++){
   Vector2 delta=new Vector2(.11f,.06f);
   if(mode==0)surface.globalReflectionOffset=global+delta;
   if(mode==1)surface.pieceReflectionOffset=piece+delta;
   if(mode==2)surface.tileReflectionOffset=tile+delta;
   if(mode==3)surface.individualReflectionOffsets=new[]{new GlossyFloorReflection.IndividualOffset{target=singleTile,individualReflectionOffset=delta}};
   surface.RefreshNow();int changed=0;
   for(int i=0;i<list.Count;i++){
    var b=Block(list[i]);bool isTile=b.GetFloat("_TileMode")>.5f;
    bool intended=mode==0||(mode==1&&!isTile)||(mode==2&&isTile)||(mode==3&&isTile&&b.GetMatrix("_SourceToWorld")==singleTile.localToWorldMatrix);
    Vector4 value=b.GetVector("_ReflectionTransform");Vector2 difference=new Vector2(value.x-before[i].x,value.y-before[i].y);
    Check((difference-(intended?delta:Vector2.zero)).sqrMagnitude<.000001f,"Offset routing "+mode+" source "+i);if(difference.sqrMagnitude>.000001f)changed++;
    if(isTile){var mask=list[i].transform.Find("GlossyTileOcclusion").GetComponent<MeshRenderer>();Check((Block(mask).GetVector("_ReflectionTransform")-value).sqrMagnitude<.000001f,"Tile mask follows offset "+mode);Check(mask.sortingOrder<list[i].sortingOrder,"Occlusion before tile side");}
   }
   if(mode==3)Check(changed==1,"Only chosen tile reflection moved");
   surface.globalReflectionOffset=global;surface.pieceReflectionOffset=piece;surface.tileReflectionOffset=tile;surface.individualReflectionOffsets=individual;surface.RefreshNow();
  }
 }
 public static void Capture(Camera cam,string name){Directory.CreateDirectory("Reports/GlossyFloorReflection/FullTile");var prev=cam.targetTexture;var active=RenderTexture.active;var rt=new RenderTexture(1280,720,24);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes("Reports/GlossyFloorReflection/FullTile/"+name+".png",tex.EncodeToPNG());}finally{cam.targetTexture=prev;RenderTexture.active=active;rt.Release();Object.Destroy(rt);Object.Destroy(tex);}}
}
