internal sealed partial class Wardrobe
{
    // Artwork IDs are not menu indices. 5 belongs to the lowered hood.
    internal const int Chibi=23;
    internal const double ChibiRestHeight=136;
    Frame[] cozy;

    // Panels are in logical pixels, anchored to the same ground as the
    // original outfits. Keep head size stable as the knees come forward.
    void LoadChibi(){
        actions=Set("q23Daily",151,186,168,168);
        reactions[0]=Set("q23Face",168,168,168,168);
        reactions[1]=Set("q23Hands",180,180,180,180);
        reactions[2]=Set("q23Gift",168,168,168,168);
        cozy=new Frame[3];
        Sheet("q23Cozy",cozy,new double[]{180,ChibiRestHeight,ChibiRestHeight});

        var bend=new Frame[3];
        Sheet("q23Seat",bend,new double[]{175,164,151});
        // Use the same seated pose at each end of the stool sequence. The
        // curious gesture touches the cheek instead of tilting the head.
        sitting=new[]{Still[0],bend[0],bend[1],React(0)};
        floor=new[]{Still[0],bend[0],bend[1],bend[2],Still[2]};
        tilt=new[]{React(0),React(0),React(1),React(1)};
        var chibiTurns=Set("q23Turn",180,180,180,180);
        aside=new[]{Still[0],chibiTurns[0],chibiTurns[1],chibiTurns[2]};
        // Keep her feet still as she glances sideways.
        chibiTurns[0].Pivot=-3.2;
        chibiTurns[1].Pivot=-5;
        chibiTurns[2].Pivot=-5;
    }
    internal Frame ChibiPillow(double age){return cozy[age%19<6?1:2];}
    internal Frame ChibiWave(double age){
        if(age<.18)return React(4);
        // Two small waves and then a quiet open palm.
        return age<1.18&&(int)((age-.18)*4)%2==1?cozy[0]:React(5);
    }
}
