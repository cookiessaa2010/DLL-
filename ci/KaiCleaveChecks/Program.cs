using System;
using System.IO;
using System.Linq;
using System.Text;
using KaiCleave;

internal static class Program
{
    private static int _checks;

    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
        _checks++;
    }

    private static void SwingCases()
    {
        // Selected progress pairs from the old trace. The new ready/release events
        // are controlled inputs. The old trace does not include animation stages.
        int[] elapsed = { 855,816,837,871,834,773,836,866,822,872,823,772 };
        int[] previous = { 75,225,397,323,221,256,306,305,426,137,381,309 };
        int[] next = { 225,205,362,286,217,306,316,426,449,219,597,325 };
        for (int i=0; i<elapsed.Length; i++)
        {
            foreach (int channel in new[] { 0,1,2 })
            {
                var swing = new SwingWindow();
                swing.Contact(0, 0, previous[i]/1000f, 0);
                Check(swing.Register(11,12)==HitDecision.Accept, "first");
                swing.Observe(channel,0);
                swing.Observe(0,channel);
                var reset = swing.Contact(0,0,next[i]/1000f,elapsed[i]/1000d);
                Check(reset==(channel==0 ? SwingBoundary.Same : SwingBoundary.Release), "boundary");
                Check(swing.Register(11,12)==(channel==0 ? HitDecision.Duplicate : HitDecision.Accept), "same victim");
                swing.Observe(0,channel);
                Check(swing.Contact(0,0,next[i]/1000f,elapsed[i]/1000d)==SwingBoundary.Same,"same release");
                Check(swing.Register(11,12)==HitDecision.Duplicate,"repeat inside swing");
            }
        }
        for (int cap=1; cap<=32; cap++)
        {
            var w=new SwingWindow();
            w.Contact(0,0,.4f,0);
            for (int i=0; i<cap; i++) Check(w.Register(i,cap)==HitDecision.Accept,"under cap");
            Check(w.Register(cap,cap)==HitDecision.Limit && w.Count==cap,"cap");
            Check(w.Register(0,cap)==HitDecision.Duplicate,"duplicate at cap");
            int id=w.Id;
            w.Cancel(id,0);
            Check(w.Count==cap-1 && w.Register(0,cap)==HitDecision.Accept,"other mod skipped original");
            w.Observe(1,0);
            w.Observe(0,2);
            Check(w.Contact(0,0,.41f,.1)==SwingBoundary.Same,"unrelated channel");
            Check(w.Contact(1,0,.45f,.2)==SwingBoundary.Weapon && w.Count==0,"slot");
            w.Register(0,cap);
            w.Cancel(id,0);
            Check(w.Count==1,"old reservation");
        }
        var a=new SwingWindow();
        a.Contact(1,0,.55f,0);
        Check(a.Contact(1,0,.55f,.900)==SwingBoundary.Same,"900 ms");
        Check(a.Contact(1,0,.55f,1.801)==SwingBoundary.Timeout,"901 ms");
        Check(a.Contact(1,0,.49f,1.805)==SwingBoundary.Progress,"progress");
        Check(a.Contact(1,0,.49f,.1)==SwingBoundary.ClockReset,"clock reset");
        var b=new SwingWindow();
        b.Contact(1,0,.2f,0);
        Check(b.Contact(1,1,.25f,.2)==SwingBoundary.Direction,"direction");
        Check(b.Contact(1,1,.25f,.2)==SwingBoundary.Same,"paused");
        b.Observe(2,0);
        b.Observe(0,0);
        b.Observe(0,2);
        Check(b.Contact(1,1,.28f,.3)==SwingBoundary.Same,"cancelled ready");
    }

    private static void FileCases(string dir)
    {
        string path=Path.Combine(dir,"KaiCleave.ini");
        const string defaults="[General]\nEnabled=True\nDebugLogging=False\n";
        ConfigFile.Save(path,defaults);
        Check(File.ReadAllText(path)==defaults,"create");
        File.WriteAllText(path,"# заметка\nEnabled=False\nenabled=FALSE\nThirdParty=8\n");
        ConfigFile.Save(path,defaults);
        string[] lines=File.ReadAllLines(path);
        var values=ConfigFile.Parse(lines);
        Check(lines.Contains("# заметка") && values["thirdparty"]=="8","unknown keys");
        Check(values["ENABLED"]=="True" && values["debuglogging"]=="False","known keys");
        Check(!Directory.GetFiles(dir,"*.tmp").Any(),"temp");
        bool rejected=false;
        try { ConfigFile.Save(Path.Combine(dir,"missing","test.ini"),defaults); }
        catch (DirectoryNotFoundException) { rejected=true; }
        Check(rejected,"missing directory must not report success");
        File.WriteAllBytes(path,new byte[]{0xff,0xff,0xff});
        try { ConfigFile.Save(path,defaults); throw new Exception("invalid UTF8 was overwritten"); }
        catch (DecoderFallbackException) { Check(File.ReadAllBytes(path).Length==3,"preserve malformed input"); }
        Lang.Load(dir);
        Check(Lang.Pick("да","yes")=="yes","language fallback");
        foreach (var lang in new[] {"RU","ENG","ru","ENG"})
        {
            File.WriteAllText(Path.Combine(dir,"LANGUAGE.current.txt"),lang+"\r\n");
            Lang.Load(dir);
            Check(Lang.Pick("да","yes")==(lang=="ENG" ? "yes":"да"),"language round-trip");
        }
        string log=Path.Combine(dir,"KaiCleave.log");
        File.WriteAllText(log,new string('X',1023));
        var writer=new LogWriter(log,1024);
        writer.Write("последняя строка");
        Check(writer.Stop(),"log stopped");
        Check(File.Exists(log+".1") && File.ReadAllText(log).Contains("последняя строка"),"rotation");
        Check(writer.Error==null && writer.Dropped==0,"write result");
        var bad=new LogWriter(dir);
        bad.Write("fail on directory");
        Check(bad.Stop() && bad.Dropped==1 && bad.Error!=null,"write error");
    }

    public static void Main(string[] args)
    {
        string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            Contracts.Verify(args[0],args[1]);
            SwingCases();
            FileCases(dir);
            Console.WriteLine("KaiCleave checks passed = " + _checks);
        }
        finally { Directory.Delete(dir,true); }
    }
}
