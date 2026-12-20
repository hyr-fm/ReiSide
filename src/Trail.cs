using System;

// One outing has a single destination. The next outing starts where she sat down.
// Only a user request can move her back to her original seat.
internal sealed class Trail
{
    public const int DefaultPace=25, DefaultMinSeconds=10, DefaultMaxSeconds=25;
    const double HalfTurn=.68, Ramp=.42, Landing=.56;
    readonly double start, end, firstLeg, firstRest, secondLeg, secondRest, peak, unit;
    readonly int sign, legs, steps1, steps2, steps3;
    double time;
    public double X {get;private set;}
    public double Distance {get;private set;}
    public double PhaseDistance {get;private set;}
    public int SectionSteps {get;private set;}
    public double StepWidth {get{return unit;}}
    public double Turn {get;private set;}
    public bool Leftward {get{return sign<0;}}
    public int Stops {get;private set;}
    public string Rest {get;private set;}
    public double RestAge {get;private set;}
    public bool Complete {get;private set;}
    public double Destination {get{return end;}}
    public double Duration {get;private set;}
    public Trail(double x,double low,double high,int pace,double budget,double zoom,Random rng){
        if(high<low)throw new ArgumentException("invalid walking limits");
        X=start=Limit(x,low,high);
        Turn=.5;
        double left=X-low,right=high-X;
        // Prefer an open stretch. Never turn back to fill a timer at the screen edge.
        double need=Math.Min(85,Math.Max(left,right)*.58);
        sign=left<need?1:right<need?-1:rng.NextDouble()<(left+30)/(left+right+60)?-1:1;
        double room=sign<0?left:right;
        peak=Math.Max(1,pace)*(.83+rng.NextDouble()*.17);
        // A larger pet still walks slowly. Limit scaling of step length at extreme zoom.
        double half=Stride.Cycle*.5*Limit(Math.Sqrt(zoom),.74,1.4);
        double available=Math.Max(0,budget-2*HalfTurn-Landing-.45);
        double maxLength=Math.Min(room,Math.Max(0,available-Ramp)*peak);
        if(maxLength<3){
            end=X;Complete=true;return;
        }
        // Two short legs and an unhurried pause are typical. Longer outings can have two pauses.
        double pause1=1.9+rng.NextDouble()*2.8, pause2=2.3+rng.NextDouble()*3.5;
        int count=1;
        if(maxLength>=half*2 && available>=2*Ramp+2*half/peak+2){
            count=2;
            pause1=Math.Min(pause1,available-2*Ramp-2*half/peak);
        }
        if(count==2&&maxLength>=half*6&&available>=3*Ramp+6*half/peak+pause1+pause2&&rng.NextDouble()<.52)
            count=3;
        firstRest=count>1?pause1:0;
        secondRest=count>2?pause2:0;
        double distanceBudget=(available-count*Ramp-firstRest-secondRest)*peak;
        double cap=Math.Min(room,Math.Min(distanceBudget,half*(count*4+2)));
        double preferred=cap*(.64+.33*rng.NextDouble());
        int steps=Math.Max(count,(int)Math.Floor(preferred/half));
        unit=Math.Min(half,cap/steps);
        // Keep each pause between two grounded steps, never midway through a stride.
        legs=count;
        steps1=legs==1?steps:Math.Max(1,Math.Min(steps-legs+1,(int)Math.Round(steps*(.72+.53*rng.NextDouble())/legs)));
        steps2=legs==3?Math.Max(1,(steps-steps1)/2):steps-steps1;
        steps3=steps-steps1-steps2;
        firstLeg=TimeFor(steps1);
        secondLeg=TimeFor(steps2);
        end=start+sign*steps*unit;
        Duration=2*HalfTurn+firstLeg+firstRest+secondLeg+secondRest+TimeFor(steps3)+Landing;
    }
    static double Limit(double x,double a,double b){return Math.Max(a,Math.Min(x,b));}
    double TimeFor(int n){return n<1?0:n*unit/peak+Math.Min(Ramp,n*unit/peak);}
    void Locate(double steps,int previous){
        Distance=steps*unit;
        X=start+sign*Distance;
        PhaseDistance=(steps-previous)*Stride.Cycle*.5;
    }
    // Integrate a trapezoidal velocity curve so the first and final footfall ease in and out.
    void Move(double t,int previous,int n,double total){
        SectionSteps=n;
        double travelTime=n*unit/peak;
        double r=total-travelTime;
        double integrated=t<r?t*t/(2*r):t>total-r?travelTime-(total-t)*(total-t)/(2*r):t-.5*r;
        Locate(previous+n*Limit(integrated/travelTime,0,1),previous);
    }
    void WaitAt(int step,double t,int n){
        Locate(step,step);
        Stops=n;RestAge=t;Rest="pause";
    }
    public void Step(double dt){
        if(Complete)return;
        time+=Math.Max(0,dt);
        double t=time;
        Rest=null;RestAge=0;Turn=-1;SectionSteps=0;
        if(t<HalfTurn){Turn=.5+.5*t/HalfTurn;return;}
        t-=HalfTurn;
        if(t<firstLeg){Move(t,0,steps1,firstLeg);return;}
        t-=firstLeg;
        if(legs>=2){
            if(t<firstRest){WaitAt(steps1,t,1);return;}
            t-=firstRest;Stops=1;
            if(t<secondLeg){Move(t,steps1,steps2,secondLeg);return;}
            t-=secondLeg;
        }
        if(legs==3){
            if(t<secondRest){WaitAt(steps1+steps2,t,2);return;}
            t-=secondRest;Stops=2;
            double tail=TimeFor(steps3);
            if(t<tail){Move(t,steps1+steps2,steps3,tail);return;}
            t-=tail;
        }
        int all=steps1+steps2+steps3;
        Locate(all,all);Stops=legs;
        Turn=.5*Math.Min(1,t/HalfTurn);
        // Remain in the matching walk cycle until the seated pose takes over.
        if(t>=HalfTurn)RestAge=t-HalfTurn;
        Complete=time>=Duration;
    }
}
