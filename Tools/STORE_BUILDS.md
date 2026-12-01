# Running Late: compilaciones para pruebas

Requiere Unity de la versión exacta del proyecto con el módulo de plataforma, proyecto cerrado y fastlane para subir. Por defecto compila y sube a Play Internal o TestFlight. Ejemplos (confirma que los números no fueron usados en las tiendas):

```sh
Tools/store-build.sh android --version 1.0.3 --build-number 8
Tools/store-build.sh ios --version 1.0.3 --build-number 4
```

Crea una sola vez `~/.config/running-late/store.env` con permisos `chmod 600`, fuera de Git. Contiene asignaciones shell de confianza como:

```sh
RL_PLAY_JSON='/ruta/privada/cuenta-google-play.json'
RL_ANDROID_PACKAGE='id.exacto.de.play.console'
RL_APPLE_TEAM_ID='ID_EQUIPO_APPLE'
RL_ASC_KEY_JSON='/ruta/privada/clave-fastlane-app-store-connect.json'
```

Android necesita el keystore existente configurado; no reemplaces la clave. iOS requiere Xcode, cuenta, certificado y perfiles válidos. El script genera un plist de exportación con firma automática; para firma manual configura `RL_EXPORT_OPTIONS` con la ruta a un plist existente. No guarda secretos en Git ni rota claves.

Usa `--build-only` para generar AAB o IPA sin subir; `--xcode-only` exporta el proyecto Xcode de iOS sin requerir firma ni acceso de tienda. `--upload` sigue siendo válido. Los intentos usan carpetas distintas en `Builds/store-test/`. Los logs de Unity/Xcode están allí. Una subida aceptada no prueba procesamiento de tienda ni disponibilidad para testers. El script no envía a revisión pública ni publica en producción; revisa los ajustes de Unity antes de hacer commit.
