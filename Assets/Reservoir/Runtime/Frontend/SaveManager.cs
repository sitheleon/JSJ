using System;
using System.IO;
using UnityEngine;
namespace Reservoir {
[Serializable] public sealed class ValveSave { public string id; public bool closed; }
[Serializable] public sealed class ProgressSave {
 public string game="RESERVOIR"; public int version=1; public string scene="Level_Reservoir_Final";
 public string checkpointId; public Vector3 position; public float yaw;
 public int health=100; public float hydration=100; public int magazine=8,reserve=24,mission;
 public bool pumpRunning=true; public ValveSave[] valves=Array.Empty<ValveSave>();
 public int[] inventoryTypes=Array.Empty<int>(); public float[] inventoryAmounts=Array.Empty<float>();
 public string[] collected=Array.Empty<string>(),deadEnemies=Array.Empty<string>(),spoken=Array.Empty<string>(),horror=Array.Empty<string>();
 public string savedUtc;
}
public static class SaveManager {
 public const int Version=1;

 public static string TestDirectory { get; set; }

 public static string DirectoryPath {
  get {

   if(Debug.isDebugBuild && !string.IsNullOrEmpty(TestDirectory)) return TestDirectory;

   return Application.persistentDataPath;
  }
 }
 public static string FilePath=>Path.Combine(DirectoryPath,"reservoir-progress.json");
 public static bool Exists=>File.Exists(FilePath);
 public static bool HasValidSave=>TryRead(out _,out _);
 static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
 public static bool Validate(ProgressSave data,out string error) {
  error="저장 데이터를 읽을 수 없습니다.";
  if(data==null||data.game!="RESERVOIR")return false;
  if(data.version!=Version){error="지원하지 않는 저장 버전입니다. 새 게임을 시작해 주세요.";return false;}
  if(data.scene!="Level_Reservoir_Final"||string.IsNullOrWhiteSpace(data.checkpointId)||!Finite(data.position.x)||!Finite(data.position.y)||!Finite(data.position.z)||!Finite(data.yaw)||!Finite(data.hydration))return false;
  if(data.mission<0||data.mission>(int)MissionStage.Escape||data.health<=0||data.health>100||data.hydration<0||data.hydration>100||data.magazine<0||data.magazine>8||data.reserve<0||data.reserve>999)return false;
  if(data.inventoryTypes==null)data.inventoryTypes=Array.Empty<int>();if(data.inventoryAmounts==null)data.inventoryAmounts=Array.Empty<float>();
  if(data.inventoryTypes.Length!=data.inventoryAmounts.Length||data.inventoryTypes.Length>PlayerInventory.DefaultSlotCount*PlayerInventory.DefaultStackLimit)return false;
  for(int i=0;i<data.inventoryTypes.Length;i++)if(!Enum.IsDefined(typeof(RecoveryItemType),data.inventoryTypes[i])||!Finite(data.inventoryAmounts[i])||data.inventoryAmounts[i]<=0||data.inventoryAmounts[i]>1000)return false;
  if(data.valves==null||data.valves.Length!=2||data.collected==null||data.deadEnemies==null||data.spoken==null||data.horror==null)return false;
  if(string.IsNullOrEmpty(data.valves[0].id)||string.IsNullOrEmpty(data.valves[1].id)||data.valves[0].id==data.valves[1].id)return false;
  bool closed=data.valves[0].closed&&data.valves[1].closed;
  if(data.mission<(int)MissionStage.CloseValves&&(data.valves[0].closed||data.valves[1].closed))return false;
  if((data.mission>=(int)MissionStage.StopPump&&!closed)||(data.mission==(int)MissionStage.Escape&&data.pumpRunning)||(data.mission<(int)MissionStage.Escape&&!data.pumpRunning))return false;
  error="";return true;
 }
 public static bool TryRead(out ProgressSave data,out string error) {
  data=null;error="저장된 게임이 없습니다.";
  try {
   if(!Exists)return false;
   var info=new FileInfo(FilePath);if(info.Length>1024*1024){error="저장 파일의 크기가 올바르지 않습니다.";return false;}
   data=JsonUtility.FromJson<ProgressSave>(File.ReadAllText(FilePath));
   if(!Validate(data,out error)){data=null;return false;}return true;
  }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException){error="저장 파일이 손상되었거나 읽을 수 없습니다.";data=null;return false;}
 }
 public static bool Write(ProgressSave data,out string error) {
  if(!Validate(data,out error))return false;
  var temporary=FilePath+".tmp";
  try {
   Directory.CreateDirectory(DirectoryPath);data.savedUtc=DateTime.UtcNow.ToString("O");
   using(var stream=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None))
   using(var writer=new StreamWriter(stream)){writer.Write(JsonUtility.ToJson(data,true));writer.Flush();stream.Flush(true);}
   if(File.Exists(FilePath))File.Replace(temporary,FilePath,FilePath+".bak");else File.Move(temporary,FilePath);
   error="체크포인트에 저장했습니다.";return true;
  }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){error="게임을 저장할 수 없습니다. 저장 경로의 권한과 여유 공간을 확인하세요.";return false;}
 }
 public static bool Clear(out string error) {
  try{if(Exists)File.Delete(FilePath);if(File.Exists(FilePath+".bak"))File.Delete(FilePath+".bak");error="";return true;}
  catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){error="기존 저장 파일을 초기화할 수 없습니다.";return false;}
 }
}
}


