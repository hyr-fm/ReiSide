using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

// Exercise the executable's own pose gallery without a real desktop or store.
internal static partial class Probe {
    static void Run(){
        MethodInfo[] gallery={assembly.GetType("Gallery").GetMethod("Render"),assembly.GetType("Verification").GetMethod("Render")};
        foreach(int id in Appearances()){
            object art=Make("Wardrobe",id);
            foreach(var m in gallery)m.Invoke(null,new[]{art});
            Console.WriteLine("Reviewed {0} from {1}",id,assembly.GetName().Version);
        }
    }
}
