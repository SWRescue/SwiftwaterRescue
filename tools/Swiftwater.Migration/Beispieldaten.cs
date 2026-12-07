using Microsoft.Data.Sqlite;

namespace Swiftwater.Migration;

/// <summary>
/// Erzeugt eine SQLite-Datenbank im Schema des PHP-Systems mit erfundenen Personen (Entscheid: synthetische Daten,
/// nie echte). Zwei Organisationen teilen sich zwei Personen, damit die Zuordnung etwas vorzuschlagen hat.
/// </summary>
public static class Beispieldaten
{
    /// <summary>Passwort aller erfundenen Konten.</summary>
    public const string Passwort = "Beispiel-2026!";

    private static readonly string[][] Personen =
    [
        ["lena.muster", "Lena Muster"], ["tim.beispiel", "Tim Beispiel"], ["mia.probe", "Mia Probe"],
        ["noah.test", "Noah Test"], ["lea.fiktiv", "Lea Fiktiv"], ["jan.erfunden", "Jan Erfunden"],
    ];

    private static readonly string Schema = """
        CREATE TABLE users(id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT UNIQUE, name TEXT, pass_hash TEXT, is_admin INT DEFAULT 0,
          active INT DEFAULT 1, photo MEDIUMTEXT, token TEXT, exercise_mode INT DEFAULT 0, must_change INT DEFAULT 0, last_login BIGINT NULL,
          purged INT DEFAULT 0, lang TEXT NULL, speed_unit TEXT NULL, totp_secret TEXT NULL);
        CREATE TABLE roles(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT, color TEXT, is_lead INT DEFAULT 0, active INT DEFAULT 1,
          is_post INT DEFAULT 0, can_message INT DEFAULT 1, can_voice INT DEFAULT 1, sec INT DEFAULT 0);
        CREATE TABLE modes(id INTEGER PRIMARY KEY AUTOINCREMENT, code TEXT UNIQUE, name TEXT, share_location INT DEFAULT 1, active INT DEFAULT 1,
          lead_rights INT DEFAULT 0, counts INT DEFAULT 1, sec INT DEFAULT 0);
        CREATE TABLE settings(k TEXT PRIMARY KEY, v TEXT);
        CREATE TABLE uroles(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT, perms TEXT, sys TEXT NULL, def INT DEFAULT 0);
        CREATE TABLE user_uroles(user_id INT, urole_id INT, PRIMARY KEY(user_id, urole_id));
        CREATE TABLE ext_templates(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT, descr TEXT, role_id INT NULL, lat DOUBLE NULL, lon DOUBLE NULL,
          active INT DEFAULT 1, abbr TEXT NULL, color TEXT NULL);
        CREATE TABLE skills(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT, descr TEXT NULL, cat TEXT NULL, exp TEXT, n INT DEFAULT 1, warn INT DEFAULT 30,
          self INT DEFAULT 1, req INT DEFAULT 0, grp TEXT NULL, sort INT NULL, active INT DEFAULT 1, req_grp TEXT NULL);
        CREATE TABLE user_skills(id INTEGER PRIMARY KEY AUTOINCREMENT, user_id INT, skill_id INT, done_at BIGINT, note TEXT NULL, created_by INT,
          created_at BIGINT, removed INT DEFAULT 0);
        CREATE TABLE inc_groups(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT, color TEXT, pos INT DEFAULT 0, active INT DEFAULT 1, show_name INT DEFAULT 1);
        CREATE TABLE inc_group_members(group_id INT, user_id INT, PRIMARY KEY(group_id, user_id));
        CREATE TABLE absences(id INTEGER PRIMARY KEY AUTOINCREMENT, user_id INT, from_at BIGINT, until_at BIGINT NULL, kind TEXT, note TEXT NULL,
          created_by INT, created_at BIGINT, removed INT DEFAULT 0);
        CREATE TABLE inc_kinds(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT, color TEXT, pos INT DEFAULT 0, active INT DEFAULT 1, deleted INT DEFAULT 0,
          perm TEXT, alarm TEXT, mode_up INT DEFAULT 0, rec INT DEFAULT 0, air INT DEFAULT 0, feat_off TEXT NULL, grp_off TEXT NULL, grp_def TEXT NULL,
          persons INT DEFAULT 0, open_all INT DEFAULT 0, plans INT DEFAULT 0, snd TEXT NULL, msg_lvl TEXT NULL, end_lvl TEXT NULL,
          map_off TEXT NULL, map_def TEXT NULL, sec INT DEFAULT 0, ref INT DEFAULT 1);
        """;

    /// <summary>
    /// Schreibt eine Beispieldatenbank. <paramref name="variante"/> 0 und 1 ergeben zwei Organisationen mit
    /// gemeinsamen Personen: «lena.muster» in beiden gleich, «Tim Beispiel» mit anderem Anmeldenamen.
    /// </summary>
    public static void Schreiben(string pfad, int variante, DateTimeOffset jetzt)
    {
        if (File.Exists(pfad))
        {
            throw new IOException($"«{pfad}» gibt es schon; das Werkzeug überschreibt keine Datenbank.");
        }

        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = pfad, Pooling = false }.ToString());
        db.Open();
        Ausfuehren(db, Schema);
        var t = jetzt.ToUnixTimeSeconds();
        var hash = BCrypt.Net.BCrypt.HashPassword(Passwort, workFactor: 10).Replace("$2a$", "$2y$", StringComparison.Ordinal);

        var personen = variante == 0 ? Personen[..4] : [Personen[0], ["tim.b", "Tim Beispiel"], Personen[4], Personen[5]];
        foreach (var (p, i) in personen.Select((p, i) => (p, i)))
        {
            Ausfuehren(db, "INSERT INTO users(username,name,pass_hash,active,must_change,last_login,lang,speed_unit) VALUES($u,$n,$h,$a,0,$l,$s,$e)",
                ("$u", p[0]), ("$n", p[1]), ("$h", hash), ("$a", i == 3 ? 0 : 1), ("$l", t - (i * 86_400) - variante),
                ("$s", i == 1 ? "fr" : null), ("$e", i == 2 ? "kmh" : null));
        }

        Ausfuehren(db, """
            INSERT INTO uroles(name,perms,sys,def) VALUES('Systemadministrator','[]','admin',0);
            INSERT INTO uroles(name,perms,sys,def) VALUES('Einsatzleitung','["lead_any","inc_start","cfg_inc","users"]',NULL,0);
            INSERT INTO uroles(name,perms,sys,def) VALUES('Mitglied','["ex_start","start_3","altes_recht"]',NULL,1);
            INSERT INTO user_uroles VALUES(1,1); INSERT INTO user_uroles VALUES(2,2); INSERT INTO user_uroles VALUES(3,3); INSERT INTO user_uroles VALUES(4,3);
            INSERT INTO inc_groups(name,color,pos,active,show_name) VALUES('Boot','#1d7fd1',1,1,1);
            INSERT INTO inc_groups(name,color,pos,active,show_name) VALUES('Ufer','#f80',2,1,0);
            INSERT INTO inc_group_members VALUES(1,1); INSERT INTO inc_group_members VALUES(1,2); INSERT INTO inc_group_members VALUES(2,3);
            INSERT INTO roles(name,color,is_lead,is_post,can_message,can_voice,sec) VALUES('Einsatzleitung','#d62828',1,0,1,1,0);
            INSERT INTO roles(name,color,is_lead,is_post,can_message,can_voice,sec) VALUES('Sicherungsposten','#2a9d8f',0,1,1,0,0);
            INSERT INTO roles(name,color,is_lead,is_post,can_message,can_voice,sec) VALUES('Verpflegung','#999',0,0,0,0,1);
            INSERT INTO modes(code,name,share_location,lead_rights,counts,sec) VALUES('direct','Komme direkt',1,0,1,0);
            INSERT INTO modes(code,name,share_location,lead_rights,counts,sec) VALUES('later','Komme später',1,0,1,0);
            INSERT INTO modes(code,name,share_location,lead_rights,counts,sec) VALUES('remote','Unterstütze von zu Hause',0,1,0,0);
            INSERT INTO modes(code,name,share_location,lead_rights,counts,sec) VALUES('help','Helfe mit',1,0,1,1);
            INSERT INTO modes(code,name,share_location,lead_rights,counts,sec) VALUES('join','Nehme teil',0,0,1,2);
            INSERT INTO ext_templates(name,descr,role_id,lat,lon,active,abbr,color) VALUES('Polizei','Seepolizei mit Boot',2,47.05,7.2,1,'POL','#0033a0');
            INSERT INTO ext_templates(name,descr,role_id,active) VALUES('Feuerwehr',NULL,NULL,1);
            INSERT INTO skills(name,cat,exp,n,warn,self,req,grp,sort,active) VALUES('Rettungsschwimmen','Wasser','months',24,60,1,1,'[1]',1,1);
            INSERT INTO skills(name,cat,exp,n,warn,self,req,grp,sort,active) VALUES('Erste Hilfe','Medizin','year',1,30,0,1,NULL,2,1);
            INSERT INTO skills(name,cat,exp,n,warn,self,req,grp,sort,active) VALUES('Alter Kurs',NULL,'none',1,30,1,0,NULL,3,0);
            INSERT INTO inc_kinds(name,color,pos,perm,alarm,rec,air,feat_off,grp_off,grp_def,persons,sec,ref,snd,msg_lvl)
              VALUES('Wasserrettung','#d62828',1,'inc_start','crit',1,1,'["voice","gibts_nicht"]','[]','[1,2]',1,0,0,'siren_water','high');
            INSERT INTO inc_kinds(name,color,pos,perm,alarm,mode_up,plans,feat_off,grp_off,grp_def,sec,ref)
              VALUES('Übung','#1d7fd1',2,'ex_start','normal',1,1,'[]','[2]','[1]',0,0);
            INSERT INTO inc_kinds(name,color,pos,perm,alarm,sec,ref) VALUES('Verpflegung','#999999',3,'start_3','low',1,2);
            INSERT INTO inc_kinds(name,color,pos,perm,alarm,deleted,active,sec,ref) VALUES('Alt','#123456',4,'inc_start','normal',1,0,0,0);
            INSERT INTO settings(k,v) VALUES('lang','de'); INSERT INTO settings(k,v) VALUES('speed_unit','both');
            INSERT INTO settings(k,v) VALUES('msg_no_role','0'); INSERT INTO settings(k,v) VALUES('snd_default','pager');
            INSERT INTO settings(k,v) VALUES('applog_days','90'); INSERT INTO settings(k,v) VALUES('sym','{}');
            """);
        Ausfuehren(db, "INSERT INTO user_skills(user_id,skill_id,done_at,created_by,created_at) VALUES(1,1,$d,1,$d)", ("$d", t - (200 * 86_400)));
        Ausfuehren(db, "INSERT INTO user_skills(user_id,skill_id,done_at,created_by,created_at) VALUES(2,2,$d,1,$d)", ("$d", t - (30 * 86_400)));
        Ausfuehren(db, "INSERT INTO user_skills(user_id,skill_id,done_at,created_by,created_at) VALUES(3,3,$d,1,$d)", ("$d", t - (900 * 86_400)));
        Ausfuehren(db, "INSERT INTO absences(user_id,from_at,until_at,kind,note,created_by,created_at) VALUES(2,$v,$b,'abs','Ferien',2,$v)",
            ("$v", t + 86_400), ("$b", t + (8 * 86_400)));
        Ausfuehren(db, "INSERT INTO absences(user_id,from_at,until_at,kind,note,created_by,created_at) VALUES(3,$v,NULL,'sus',NULL,1,$v)", ("$v", t - 86_400));
        Ausfuehren(db, "INSERT INTO absences(user_id,from_at,until_at,kind,created_by,created_at,removed) VALUES(1,$v,NULL,'abs',1,$v,1)", ("$v", t));
    }

    private static void Ausfuehren(SqliteConnection db, string sql, params (string Name, object? Wert)[] parameter)
    {
        using var befehl = db.CreateCommand();
        befehl.CommandText = sql;
        foreach (var (name, wert) in parameter)
        {
            befehl.Parameters.AddWithValue(name, wert ?? DBNull.Value);
        }

        befehl.ExecuteNonQuery();
    }
}
