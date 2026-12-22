# Kolay Tık

Eski bir programda art arda yapmanız gereken tıklamaları bir kez kaydeder ve
size **tek düğme** olarak verir. Sonra o işi tek tıkla yaptırırsınız.
Kurulum gerektirmez; USB bellekten de çalışır.

## İndir

### [⬇ KolayTik.exe'yi indir](https://github.com/kursatkaankara/KolayTik/releases/latest/download/KolayTik.exe)

İnen dosya programın kendisidir, başka dosya gerekmez. Çift tıklayın, çalışır.
Ayar dosyası ilk açılışta kendiliğinden oluşur.

Kullanım kılavuzu da yanında olsun isterseniz:
[KolayTik.zip](https://github.com/kursatkaankara/KolayTik/releases/latest/download/KolayTik.zip)
(program + KULLANIM.txt; önce "Tümünü ayıkla" deyip sonra açın).

Bağlantılar her zaman en son sürümü indirir. Eski sürümler:
[Sürümler](https://github.com/kursatkaankara/KolayTik/releases)

## İlk açılış

1. `KolayTik.exe`'yi kendine ait bir klasöre koyun (ör. `Masaüstü\KolayTik`
   ya da USB bellek). Ayarlarınız ve kayıtlı hareketleriniz aynı klasördeki
   `KolayTik.ini` dosyasında tutulur.
2. Çift tıklayın.
3. Program dijital imzalı olmadığı için:
   - Tarayıcı indirirken uyarırsa dosyayı **sakla / koru** seçin.
   - Windows "Windows bilgisayarınızı korudu" derse **Ek bilgi → Yine de çalıştır**.
   - Kurum bilgisayarında bu adım engelliyse bilgi işlem biriminden programın
     izin listesine alınmasını isteyin.

Gerekenler: Windows 7, 8, 10 veya 11 ve .NET Framework 4
(Windows 8, 10 ve 11'de hazır gelir).

## Kullanım

1. **● Hareket Kaydet** düğmesine basın.
2. Başlangıç noktasında farenin **sağ tuşuna** basın. Kayıt başlar.
3. İşi her zamanki gibi sol tıkla yapın.
4. Bitince tekrar **sağ tık** yapın ve harekete bir isim verin.
5. Hareket pencereye düğme olarak eklenir. Tek tıkla çalıştırın.
   Durdurmak için **ESC**.

Kayıt sırasında eski programda normal sağ tık gerekirse (ör. menü açmak için)
**Shift + sağ tık** yapın. Bu sağ tık kaydı bitirmez, kayda eklenir ve
oynatırken aynen tekrarlanır.

Ayarlar'dan **Klavyeyi de kaydet** açılırsa kayıt sırasında yazılan metin de
kaydedilir. Kayıt düğmesinin alt satırı bunun açık mı kapalı mı olduğunu gösterir.

Ana ekrandan pencereyi her zaman üstte tutabilir ve şeffaflığını
ayarlayabilirsiniz. Programın her açılışta başlayacağı şeffaflığı Ayarlar'daki
**Varsayılan şeffaflık** kutusuna sayı yazarak belirlersiniz.

### Klavye kısayolu

Hareket düğmesine sağ tıklayıp **Kısayol ata…** seçin ve istediğiniz tuşlara
birlikte basın (ör. `Ctrl + Shift + 1` ya da `F8`). Kısayol düğmenin sağında
görünür; o tuşlara basınca hareket, hangi program öndeyse orada çalışır.
Hareket, kısayol tuşlarını bıraktığınızda başlar. Tüm kısayolları Ayarlar'daki
**Kısayolla çalıştır** ile açıp kapatabilirsiniz.

### Durdurma

**ESC** her zaman durdurur. Ayarlar'daki şu seçenekler (varsayılan: açık)
hareket düğmeyle de kısayolla da başlatılsa geçerlidir:

- **Fare oynatılınca dursun**: fareyi oynatmak, tıklamak ya da tekerleği
  çevirmek durdurur. Ne kadar oynatınca duracağını **Mesafe (piksel)** belirler
  (varsayılan 24; fazla hassas geliyorsa ör. 100–200 yapın).
- **Klavyede bir tuşa basınca dursun**: herhangi bir tuşa basmak durdurur,
  basılan tuş eski programa gitmez.

Ayrıntılı kılavuz: [KolayTik/KULLANIM.txt](KolayTik/KULLANIM.txt)

## Gizlilik

- Program internete bağlanmaz, hiçbir yere veri göndermez.
- Klavye kaydıyla yazılanlar `KolayTik.ini` dosyasında açık metin olarak
  saklanır. Kayıt sırasında şifre, ad, TC kimlik no gibi kişisel bilgi
  yazmayın.
- Klavye yalnızca klavye kaydı açıkken kayıt modunda ve bir hareket
  oynatılırken (tuşla durdurma için) dinlenir. Kısayollar Windows'un kendi
  kısayol özelliğiyle (RegisterHotKey) çalışır; bunun için klavye dinlenmez.

## Dosyanın doğruluğu

Her sürümde `SHA256.txt` bulunur. İndirdiğiniz dosyayı Windows'ta şu komutla
karşılaştırabilirsiniz:

```
certutil -hashfile KolayTik.exe SHA256
```

## Kaynaktan derleme

`kaynak` klasöründeki `derle.bat` dosyasına çift tıklayın. Windows'un içindeki
C# derleyicisini kullanır ve `KolayTik\KolayTik.exe` dosyasını üretir.
Başka bir şey kurmanız gerekmez.

## Yeni sürüm yayınlama (otomatik)

Sürümler GitHub Actions ile kendiliğinden derlenip yayınlanır
(`.github/workflows/derle-yayinla.yml`):

- `main` dalına her gönderimde program derlenir. `kaynak/AssemblyInfo.cs`
  içindeki sürüm numarası henüz yayınlanmamışsa (ör. `1.5.0.0` → `v1.5`)
  `KolayTik.exe`, `KolayTik.zip` ve `SHA256.txt` ile yeni sürüm yayınlanır.
- Sürüm açıklaması [DEGISIKLIKLER.md](DEGISIKLIKLER.md) dosyasındaki ilgili
  bölümden (`## 1.5` gibi) alınır.
- Sürüm numarası değişmediyse yayın yapılmaz; yayındaki dosyalar değişmez.
- Her pull request'te de program derlenir; hazır dosyalar o çalışmanın
  **Artifacts** kısmından indirilip denenebilir.
