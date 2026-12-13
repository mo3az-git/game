using UnityEngine;
namespace MotionV3 {
 [DisallowMultipleComponent]
 public sealed class SpinRibbon : MonoBehaviour {
  public MeshRenderer ribbons;
  public Material standing, moving, airborne;
  public enum Style { Standing, Moving, Airborne }
  public Style fallback;
  public bool followAnimator = true;
  public bool cancelShellTransform = true;
  [Min(.01f)] public float duration=.35f;
  Animator animator;
  MaterialPropertyBlock block;
  float start;
  static readonly int Phase=Shader.PropertyToID("_Phase");
  void OnEnable(){
   animator=GetComponentInParent<Animator>();
   start=Time.time;
   Sample(0,fallback);
  }
  void LateUpdate(){
   float t=(Time.time-start)/Mathf.Max(.01f,duration);
   Style mode=fallback;
   if(followAnimator && animator && animator.runtimeAnimatorController && animator.layerCount>0){
    var state=animator.IsInTransition(0)?animator.GetNextAnimatorStateInfo(0):animator.GetCurrentAnimatorStateInfo(0);
    int id=state.shortNameHash;
    if(id==Animator.StringToHash("Crash_Spin_Air"))mode=Style.Airborne;
    else if(id==Animator.StringToHash("Crash_Spin_Run"))mode=Style.Moving;
    if(id==Animator.StringToHash("Crash_Spin")||mode!=fallback||id==Animator.StringToHash("Crash_Spin_Air")||id==Animator.StringToHash("Crash_Spin_Run"))
     t=state.normalizedTime;
   }
   Sample(t,mode);
  }
  public void Sample(float time,Style mode){
   if(!ribbons)return;
   if(cancelShellTransform){
    var s=transform.localScale;
    ribbons.transform.localScale=new Vector3(1/Mathf.Max(s.x,.001f),1/Mathf.Max(s.y,.001f),1/Mathf.Max(s.z,.001f));
    ribbons.transform.localRotation=Quaternion.Inverse(transform.localRotation);
   }
   var mat=mode==Style.Airborne?airborne:mode==Style.Moving?moving:standing;
   if(ribbons.sharedMaterial!=mat)ribbons.sharedMaterial=mat;
   block??=new MaterialPropertyBlock();
   block.SetFloat(Phase,Mathf.Clamp01(time));
   ribbons.SetPropertyBlock(block);
  }
 }
}
