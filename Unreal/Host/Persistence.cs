using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Rayon;

public sealed class Persistence : IDisposable
{
    readonly string folder;
    readonly FileStream lease;
    readonly string[] files;
    readonly JsonSerializerOptions options=new(){PropertyNameCaseInsensitive=true};
    double saveAt;
    string loadedSupport;
    public string Commander {get;}
    public string Invitation {get;}
    public static string Digest(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public Persistence(string location,bool lan)
    {
        folder=Path.GetFullPath(location);
        Directory.CreateDirectory(folder);
        lease=new FileStream(Path.Combine(folder,"session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        files=["rayon-a.json","rayon-b.json"];
        Commander=Key("commander.key");
        Invitation=lan?Key("invite.key"):"";
    }
    public void Dispose()=>lease.Dispose();

    string Key(string file)
    {
        var path=Path.Combine(folder,file);
        if(!File.Exists(path))
        {
            string key=Guid.NewGuid().ToString("N");
            File.WriteAllText(path,key);
            if(!OperatingSystem.IsWindows())File.SetUnixFileMode(path,UnixFileMode.UserRead|UnixFileMode.UserWrite);
        }
        var result=File.ReadAllText(path).Trim();
        if(!Guid.TryParseExact(result,"N",out _))throw new InvalidDataException("Проверьте "+file);
        return result;
    }

    public Rules Open(long utc)
    {
        Archive best=null;
        foreach(var file in files)
        {
            string path=Path.Combine(folder,file);
            if(!File.Exists(path))continue;
            try
            {
                var a=JsonSerializer.Deserialize<Archive>(File.ReadAllBytes(path),options);
                if(a?.Valid()!=true)throw new InvalidDataException();
                if(best==null || a.Revision>best.Revision)best=a;
            }
            catch(Exception e) when (e is IOException or JsonException or InvalidDataException or
                NullReferenceException or ArgumentException or OverflowException)
            {
                Console.Error.WriteLine("archive.invalid "+file);
            }
        }
        if(best==null && files.Any(f=>File.Exists(Path.Combine(folder,f))))
            throw new InvalidDataException("Нет читаемой копии. Запись отключена.");
        var game=new Rules(best??new Archive(),utc,(int)(utc%int.MaxValue)){OnShip=true,TravelDeck=new Transit()};
        var fileOfficers=Path.Combine(folder,"officers.json");
        if(File.Exists(fileOfficers))
        {
            var ids=JsonSerializer.Deserialize<List<string>>(File.ReadAllBytes(fileOfficers));
            if(ids==null || ids.Any(x=>x==null || x.Length!=64 || !x.All(char.IsAsciiHexDigit)))
                throw new InvalidDataException("Проверьте officers.json");
            game.Data.Officers=ids.Select(s=>s.ToUpperInvariant()).Distinct().ToList();
        }
        Refresh(game);
        return game;
    }

    public void Refresh(Rules game)
    {
        string path=Path.Combine(folder,"supporters.json");
        try
        {
            var json=File.Exists(path)?File.ReadAllText(path):"{}";
            if(loadedSupport==json)return;
            var grants=JsonSerializer.Deserialize<Dictionary<string,string[]>>(json);
            if(!game.LoadSupporters(grants,s=>s.Length==64 && s.All(char.IsAsciiHexDigit)))throw new InvalidDataException();
            loadedSupport=json;
        }
        catch(Exception ex) when(ex is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
        {
            loadedSupport=null;
            game.LoadSupporters(null);
            Console.Error.WriteLine("supporters.invalid");
        }
    }

    public void Write(Rules game,bool force=false)
    {
        if(game.Data.People.Count==0 || !force && !game.Dirty && game.Now<saveAt)return;
        var archive=game.Data;
        if(!archive.Valid())throw new InvalidDataException("Сохранение не прошло проверку");
        long old=archive.Revision;
        archive.Revision=checked(old+1);
        var name=Path.Combine(folder,files[archive.Revision%2]);
        try
        {
            byte[] data=JsonSerializer.SerializeToUtf8Bytes(archive,options);
            using(var file=new FileStream(name+".new",FileMode.Create,FileAccess.Write,FileShare.None))
            {
                file.Write(data);
                file.Flush(true);
            }
            if(!File.ReadAllBytes(name+".new").AsSpan().SequenceEqual(data))throw new IOException("Запись не совпала");
            File.Move(name+".new",name,true);
            game.Dirty=false;
            saveAt=game.Now+15;
        }
        catch
        {
            archive.Revision=old;
            game.Dirty=true;
            throw;
        }
    }
}
