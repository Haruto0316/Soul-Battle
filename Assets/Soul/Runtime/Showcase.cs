using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    // Single static backdrop, outside the playable area. Reuse the live character.
    sealed class Showcase
    {
        readonly Transform stage;
        Trial mannequin;
        readonly Vector3 origin = new(0,0,-500);

        public Showcase(Parts p, Transform root)
        {
            p.Box(0,1,-2,32,14,.1f,0x1a3457);
            for (int i=-6; i<=6; i++)
                p.Box(i*.95f,1,-1.91f,.918f,9,.04f,(i&1)==0 ? 0x21496c : 0x1e4366,0);
            for (int i=0; i<96; i++)
            {
                float a = i*Mathf.PI/48;
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                p.Box(x*1.09f,.99f+y*1.09f,-.87f,.014f,.069f,.02f,i%12<10 ? 0x4f819c : Cyan,i*3.75f);
                p.Box(x*1.176f,.99f+y*1.176f,-.87f,i%4==0 ? .057f : .019f,.01f,.02f,0x7195a9,i*3.75f);
            }
            p.Box(0,-.096f,0,25,.08f,15,0x273954);
            for (int i=-7;i<8;i++)
            {
                p.Box(i,-.052f,0,.008f,.005f,14,0x4e657d);
                p.Box(0,-.052f,i,19,.005f,.008f,0x4e657d);
            }
            p.Shell(-.058f,-.019f,.764f,.764f,.764f,.764f,Ink,0,48);
            p.Shell(-.018f,-.011f,.745f,.745f,.745f,.745f,Cyan,0,48);
            p.Shell(-.01f,0,.725f,.725f,.72f,.72f,0x40556c,0,48);
            stage = p.Build("Display deck",root);
            stage.position = origin;
        }

        public bool Active => stage.gameObject.activeSelf;
        public void Hide() => stage.gameObject.SetActive(false);

        public void Draw(Camera view, Runner runner, CourseHud hud, Trial game, float time)
        {
            stage.gameObject.SetActive(true);
            bool face = hud.Dressing && hud.CloseUp;
            bool quiz = game.Profile.Code == 0 && !hud.Title;
            float height = face ? .835f : hud.Dressing ? 2.52f : 2.4f;
            float distance = face ? 1.55f : 3.33f;
            float x = height*(quiz ? .46f : .422f);
            view.fieldOfView = Mathf.Atan(height*.5f/distance)*2*Mathf.Rad2Deg;
            view.transform.SetPositionAndRotation(origin+new Vector3(x,face ? 1.514f : hud.Dressing ? .864f : .927f,distance),Quaternion.Euler(0,180,0));
            mannequin ??= new Trial(game.Tune,new Controls(),code:2);
            runner.Pose(mannequin,time,view.transform.position);
            runner.Display(origin,hud.Dressing ? hud.Rotation : -16);
        }
    }
}
