using System;
using System.Linq;
using UnityEngine;

public sealed partial class DemoDirector
{
    private static readonly string[] MapClients={"lantern","conductor","doors","letter","duck","burial"};
    private static readonly string[] MapSites={"Речной мост","Пекарня Марка","Дом писаря","Отдел крылатых писем","Бар","Кладбище"};
    private Material cityMapMaterial;
    private int revealingSite=-1;
    private float revealClock;
    private const float MapRevealSeconds=3.4f;
    private bool MapUnlocked(int i)=>results.ContainsKey(MapClients[i]);
    private bool MapRevealed(int i)=>flags.Contains("map_revealed_"+MapClients[i]);
    private void DrawCityMap(Rect sheet,Rect viewport)
    {
        if(Event.current.type!=EventType.Repaint)return;
        if(cityMapMaterial==null)cityMapMaterial=new Material(Resources.Load<Shader>("Demo/UI/CityMapReveal"));
        var foundation=Resources.Load<Texture2D>("Demo/Documents/Story/city-map-base");
        var full=Resources.Load<Texture2D>("Demo/Documents/Story/city-map-full");
        if(foundation==null||full==null)return;
        if(revealingSite<0)
        {
            for(int i=0;i<MapClients.Length;i++)if(MapUnlocked(i)&&!MapRevealed(i)){revealingSite=i;revealClock=0;break;}
        }
        if(revealingSite>=0&&!RoomSettingsUI.IsOpen&&mode=="document")
        {
            revealClock+=Time.unscaledDeltaTime;
            if(revealClock>=MapRevealSeconds)
            {
                flags.Add("map_revealed_"+MapClients[revealingSite]);revealingSite=-1;revealClock=0;Save();
            }
        }
        var progress=new float[6];
        for(int i=0;i<progress.Length;i++)progress[i]=MapRevealed(i)?1:revealingSite==i?Mathf.Clamp01(revealClock/MapRevealSeconds):0;
        cityMapMaterial.SetTexture("_FullTex",full);
        cityMapMaterial.SetVector("_ProgressA",new Vector4(progress[0],progress[1],progress[2],progress[3]));
        cityMapMaterial.SetVector("_ProgressB",new Vector4(progress[4],progress[5],0,0));
        cityMapMaterial.SetFloat("_Brightness",ReadingLampOn?1:.32f);
        cityMapMaterial.SetFloat("_RevealTime",Time.unscaledTime);
        PaperCanvas.Draw(sheet,foundation,viewport,cityMapMaterial);
    }
    private string MapDiscoveryCaption=>revealingSite>=0?"На бумаге проступает: "+MapSites[revealingSite]+"…":null;
}
