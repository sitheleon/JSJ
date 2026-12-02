using UnityEngine;
namespace Reservoir {
public sealed class FinalHudBars:MonoBehaviour {
 public PlayerHealth health;public PlayerHydration hydration;public WeaponAmmo ammo;
 public UnityEngine.UI.Image healthFill;public TMPro.TMP_Text healthText,ammoText;
 void Start(){health.HealthChanged+=Health;ammo.Changed+=Ammo;Health(health.CurrentHealth,health.MaxHealth);Ammo();}
 void OnDestroy(){if(health!=null)health.HealthChanged-=Health;if(ammo!=null)ammo.Changed-=Ammo;}
 void Health(int value,int maximum){healthFill.fillAmount=(float)value/maximum;healthFill.color=value<=25?new Color(.686f,.278f,.29f):new Color(.486f,.678f,.663f);healthText.text=value+" / "+maximum;}
 void Ammo(){ammoText.text=ammo.Magazine.ToString("D2")+" / "+ammo.Reserve.ToString("D2");}
}
}
