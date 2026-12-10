# flowchartmakerots

Windows için Türkçe akış şeması düzenleyicisi. Akış çiz, adım adım çalıştır ve sonucu test et.

## Windows x64 sürümünü indir

En güncel sürümü [GitHub Actions](https://github.com/osmantugraseker35-lab/flowchartmaker/actions/workflows/windows.yml) sayfasında son başarılı çalıştırmanın **flowchartmakerots-win-x64** paketinden indir. Ana dizindeki EXE de son sürümdür. EXE .NET çalışma zamanını içerir.

## Kullanım

- Şekiller panelinde Döngü, Fonksiyon ve Pencere var; yıldız ile favori seçebilirsin. Şekle çift tıklayıp **Ne yapsın?** menüsünü aç.
- **Dosya → Test senaryoları** gerçek çıktıyı beklenen sonuçla karşılaştırır.
- **Görünüm → Sorunları denetle** çalışmayı durduran hataları ve Bitiş'e ulaşmayan ya da hiç ulaşılamayan şekiller için uyarıları listeler.
- Ekran çıktısında yalnızca `=` işaretinden sonraki `{değişken}` içeren kısım hesaplanır: `Sonuç = {sayi} * 2` → `Sonuç = 14`. `-` ve `/` yalnızca iki yanında boşluk varsa hesaplanır; `Tarih = {g}/{a}/{y}` veya `Tel = {k}-{n}` gibi boşluksuz yazılanlar olduğu gibi gösterilir (`Tarih = 10/12/2026`).
- Tuvali kaydırmak için boş alanda sol tuşla sürükle. Birden fazla şekil seçmek için **Ctrl** ile boş alanda sürükle.
- **Dosya → EXE olarak aktar** açık şemayı bağımsız Windows uygulaması olarak kaydeder.
- **Dosya → Şema aç / içe aktar** `.akis`, `.json`, `.drawio` (draw.io / diagrams.net) ve `.fprg` (Flowgorithm) dosyalarını açar. **Dosya** menüsündeki **JSON**, **draw.io** ve **Flowgorithm (.fprg) olarak aktar** komutları şemayı bu biçimlerde kaydeder.
- Flowgorithm dosyalarındaki tam sayı (Integer) ve mantıksal (Boolean) değişkenler, diziler, kullanıcı fonksiyonları, `for` / `while` / `do` döngüleri ve `sqrt`, `len`, `Size`, `Sgn`, `Arcsin`, `Arccos`, `Arctan`, `ToFixed` (çıktıda `ToFixed(3, 2)` → `3,00`), `ToInteger` / `ToReal` (metinden sayıya), `Char`, `ToString` gibi hazır fonksiyonlar çalışır. Kendini çağıran (özyinelemeli) fonksiyonlar desteklenmez.
- Flowgorithm'e aktarırken Flowgorithm'de olmayan `floor`, `ceiling`, `round`, `sign`, `exp`, `tekmi` / `ciftmi` onun fonksiyonlarıyla aynı sonucu verecek biçimde yazılır; `x <<= n` çarpmaya çevrilir. Flowgorithm'de bit işlemi olmadığından `>>=`, `&=`, `|=`, `^=` içeren şemalar aktarılmaz.

## Kaynaktan derleme

Windows'ta .NET 10 SDK ile:

```powershell
dotnet publish flowchartmakerots.csproj -c Release
```

Çıktı: `bin/Release/net10.0-windows/win-x64/publish/flowchartmakerots.exe`.

## Lisans

Bu sürüm [Chart Maker Osman Ücretsiz Dağıtım Lisansı](LICENSE) koşullarıyla yayımlanır. Uygulamayı ve değiştirdiğin sürümleri ücretsiz paylaşabilirsin. Satış, ücretli indirme ve ücretli paket içinde dağıtım yasaktır. Daha önce MIT ile yayımlanan sürümler kendi lisans koşullarını korur.

`work` klasöründeki eski `.akis` dosyaları geriye dönük uyumluluk örnekleridir.

