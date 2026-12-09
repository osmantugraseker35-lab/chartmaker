# flowchartmakerots

Windows için Türkçe akış şeması düzenleyicisi. Akış çiz, adım adım çalıştır ve sonucu test et.

## Windows x64 sürümünü indir

[GitHub Actions derlemeleri](https://github.com/osmantugraseker35-lab/flowchartmaker/actions/workflows/windows.yml) sayfasında `main` dalının en son başarılı çalıştırmasını aç. **Artifacts** bölümünden **flowchartmakerots-win-x64** paketini indir. ZIP'i açıp `flowchartmakerots.exe` dosyasını çalıştır. EXE, .NET çalışma zamanını içerir.

Güncel EXE yalnızca yukarıdaki Actions paketindedir. Kaynak dosyaları depoda, Windows çalıştırılabilir dosyası pakette bulunur.

## Kullanım

- **Diğer şekiller** panelinde Döngü, Fonksiyon ve Pencere var. Şekle çift tıklayıp **Ne yapsın?** menüsünü aç.
- **Dosya → Şablonlar** bölümünde faktöriyel, iki arama ve beş sıralama örneği var.
- **Dosya → Test senaryoları** gerçek çıktıyı beklenen sonuçla karşılaştırır.
- Tuvali kaydırmak için boş alanda sol tuşla sürükle. Birden fazla şekil seçmek için **Ctrl** ile boş alanda sürükle.
- **Dosya → EXE olarak aktar** açık şemayı bağımsız Windows uygulaması olarak kaydeder.

## Kaynaktan derleme

Windows'ta .NET 10 SDK ile:

```powershell
dotnet publish flowchartmakerots.csproj -c Release
```

Çıktı: `bin/Release/net10.0-windows/win-x64/publish/flowchartmakerots.exe`.

## Lisans

Bu sürüm [Chart Maker Osman Ücretsiz Dağıtım Lisansı](LICENSE) koşullarıyla yayımlanır. Uygulamayı ve değiştirdiğin sürümleri ücretsiz paylaşabilirsin. Satış, ücretli indirme ve ücretli paket içinde dağıtım yasaktır. Daha önce MIT ile yayımlanan sürümler kendi lisans koşullarını korur.

`work` klasöründeki eski `.akis` dosyaları geriye dönük uyumluluk örnekleridir.
