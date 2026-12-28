using System;
using System.Collections.Generic;

// The visible activity chooses the words. Each activity has its own order,
// so pausing and resuming a video also resumes the previous set of lines.
internal sealed partial class Life
{
    static readonly Dictionary<string,string[]> tapLines=new Dictionary<string,string[]>{
        {"watch",new[]{
            "这一段，你喜欢吗？","嗯，我陪你看","坐在你旁边看，刚刚好","看完了，讲给我听吧",
            "……我在，接着看吧","一起看到最后吧","靠近一点，一起看","还想和你再看一会儿",
            "那一段，再看一次？","一起看，时间过得真快"
        }},
        {"pause",new[]{
            "先歇一会儿？","我等你一起接着看","嗯，不着急","我在这里等你",
            "等你回来，接着看吧","眼睛也歇一会儿吧","慢慢来，我等你","要不要也歇一下？"
        }},
        {"desk",new[]{
            "嗯？刚才在发呆","……没睡着，在听","你也歇一会儿吧","刚刚，想到了你",
            "在这里，刚好看见你","手心暖暖的","……托着脸有点困了","桌边的位置，留给我吧",
            "……怎么了？","找我有事吗？","你在做什么？","有什么我能做的吗？"
        }},
        {"stand",new[]{
            "叫我吗？","嗯，我在听","……我在这里","想和我说什么？",
            "看见你了","我站在这里就好","离你近一点，好吗？","嗯，陪你一会儿",
            "……怎么了？","找我有事吗？","有什么我能做的吗？"
        }},
        {"hold",new[]{
            "……很暖","再牵一会儿吧","手借给你","嗯，牵住了",
            "你的手很暖","这样就好","……不想松开","嗯，我也很安心",
            "……握手","……暖暖的"
        }},
        {"knees",new[]{
            "一起坐一会儿吧","这里很安静","嗯，我在听","就这样待一会儿，也好",
            "抱着膝盖，很暖和","旁边还有位置","……在想今天的事","你也坐过来吗？",
            "……怎么了？","你在做什么？"
        }},
        {"read",new[]{
            "一起看吗？","读到这里了","这一页，我想读给你听","……再看一页吧",
            "给你留了个书签","嗯，我记得读到哪里了","这一行，我很喜欢","想听接下来的故事吗？",
            "……怎么了？","找我有事吗？"
        }},
        {"drink",new[]{
            "喝一口吧","也给你留了一点","你也喝点水吧","水还温着",
            "一起喝，好吗？","……刚好有点渴","捧着杯子，手也暖了","慢慢喝"
        }},
        {"offer",new[]{"水还温着","嗯，慢慢喝","给你的，接好","要再来一点吗？","喝完再忙吧"}},
        {"eat",new[]{"分你一半？","……很好吃","还有一口","一起吃吧","米饭还是热的","最后一口，留给你"}},
        {"pillow",new[]{"枕头很软","……也歇一会儿吧","抱着很安心","晚一点再叫我吧","嗯，有点困了"}},
        {"sleep",new[]{"……嗯，我还在","……再睡一会儿","嗯……听见了","……好暖","……陪我一会儿吧","快要做梦了……"}},
        {"drawing",new[]{"这只猫，喜欢吗？","给你画的","胡须有点歪……","你给它取个名字吧","想再画一只"}},
        {"flowers",new[]{"这束花，给你","喜欢这个颜色吗？","……有一点香","放在窗边吧","想和你一起看花"}},
        {"stretch",new[]{"一起伸个懒腰吧","肩膀放松一点","……舒服多了","你也动一动吧"}},
        {"hand",new[]{"嗯，很暖","再牵一会儿吧","这样牵着就好","……觉得很安心"}},
        {"wave",new[]{"看见你了","嗯，在这里","也向我挥挥手吧","……你好"}},
        {"tilt",new[]{"嗯？这样吗？","……在看你","你在想什么？","这样看得更清楚吗？"}},
        {"yawn",new[]{"……有一点困了","你也早点休息","嗯，再陪你一会儿","……被你看见了"}},
        {"smile",new[]{"也想看你笑一笑","……有点开心","因为你在这里","嗯，今天很好"}},
        {"shy",new[]{"……吃饱了","下次再一起吃吧","吃不下了……","留给你，好吗？"}},
        {"hair",new[]{"头发有点乱","嗯，整理好了","还有哪里翘着吗？","……这边也理一下"}},
        {"look",new[]{"在看你","嗯，叫我吗？","……怎么了？","想看看你在做什么"}},
        {"listen",new[]{"嗯，我在听","慢慢说","还有呢？","想说的时候，我都在"}},
        {"other",new[]{"嗯？","我在听","……怎么了？","嗯，我在这里"}}
    };
    readonly Dictionary<string,Queue<string>> tapRounds=new Dictionary<string,Queue<string>>();

    string NextTapLine(string key){
        if(!tapLines.ContainsKey(key))key="other";
        Queue<string> round;
        if(!tapRounds.TryGetValue(key,out round))
            tapRounds[key]=round=new Queue<string>();
        // The last remaining phrase may just have been used by another
        // activity or a greeting. Count it as seen before refilling.
        if(round.Count==1&&round.Peek()==lastLine)round.Dequeue();
        if(round.Count==0){
            var order=(string[])tapLines[key].Clone();
            for(int i=order.Length-1;i>0;i--){
                int j=rng.Next(i+1);
                string swap=order[i];order[i]=order[j];order[j]=swap;
            }
            foreach(string line in order)round.Enqueue(line);
        }
        // Also avoid echoing a greeting or a chat reply that just appeared.
        if(round.Count>1&&round.Peek()==lastLine)round.Enqueue(round.Dequeue());
        return round.Dequeue();
    }

    internal string Tap(bool held){return RespondToTap(held,true,false);}
    internal string RespondToTap(bool held,bool first,bool allowVoice){
        if(Suspended)return null;
        if(first)Reconnect();
        else lastGesture=active;

        string key=Pose,gesture=null,record="touch";
        if(WatchSession)key=manualBreak||WatchPaused?"pause":"watch";
        else switch(key){
            case "stand":
                if(held){key="hold";gesture="hand";}
                else gesture="aside";
                break;
            case "desk":gesture="rest";break;
            case "knees":gesture="glance";break;
            case "read":gesture="listen";record="book";break;
            case "drink":gesture="offer";record="drink";break;
            case "aside":key="look";break;
            case "heart":key="smile";break;
        }
        string cue=held?LocalVoice.Hand:LocalVoice.Tap;
        bool voiced=allowVoice&&!WatchSession&&(!held||key=="hold")&&key!="sleep";
        string line=voiced&&tapLines.ContainsKey(key)?VoicedLine(cue,tapLines[key]):null;
        Say(line??NextTapLine(key));
        if(voiced)Speak(cue,Bubble);
        if(WatchSession)watchLine=BubbleVersion;
        // More lines in the same burst don't count as extra diary events.
        if(first&&key!="sleep"){
            Bond(key=="hold"?1:.5);
            Record(record);
        }
        return gesture;
    }
}
