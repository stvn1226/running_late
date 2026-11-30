# Running Late: builds de prueba

Requisitos: Unity de la versión exacta en `ProjectSettings/ProjectVersion.txt` con módulos de la plataforma, proyecto cerrado en Unity para ejecutar batch, y para subir, fastlane. Los builds se guardan en `Builds/store-test/`.

```sh
Tools/store-build.sh android --version 1.0.3 --build-number 6
Tools/store-build.sh android --version 1.0.3 --build-number 6 --upload
Tools/store-build.sh ios --version 1.0.3 --build-number 3
Tools/store-build.sh ios --version 1.0.3 --build-number 3 --upload
```

Los números son ejemplos: comprueba primero los últimos usados en la tienda; el script no consulta los contadores y Google/Apple pueden rechazar duplicados. Android utiliza el asset `BuildCredentials` y su keystore existente: confirma que la ruta corresponde a la firma correcta; no generes ni reemplaces claves. Para subir, configura `RL_PLAY_JSON` con la ruta del JSON de cuenta de servicio con acceso a Play y `RL_ANDROID_PACKAGE` con el ID exacto de la aplicación de Play. La pista es `internal`.

iOS requiere Xcode, una identidad y perfil de firma válidos, `RL_APPLE_TEAM_ID` y `RL_EXPORT_OPTIONS` con la ruta a un exportOptions.plist existente. Para subir, `RL_ASC_KEY_JSON` apunta al JSON de clave API de App Store Connect que acepta fastlane. No guardes estas credenciales en el repositorio.

Opcionales: `RL_UNITY` para especificar el ejecutable de Unity de la versión requerida, `RL_OUTPUT_DIR` para la salida. El script compila con las escenas habilitadas del proyecto, y genera logs de Unity y Xcode en la carpeta de salida. No envía a revisión ni publica en producción. Una subida exitosa no confirma procesamiento ni disponibilidad para testers. El build en batch puede modificar ajustes locales de Unity; revísalos antes de hacer commit.
