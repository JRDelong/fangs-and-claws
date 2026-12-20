# Google sign-in and cloud saves

Cloud saves use the native Android Firebase SDK plugin `GodotFirebaseAndroid` v1.0.0 for Google Authentication and Cloud Firestore. The plugin lives under `addons/GodotFirebaseAndroid` (MIT licensed). Its release notes say Godot 4.2+; the Asset Library currently lists compatibility through Godot 4.7, so Android export on this Godot 4.8 project still needs a device/build check. The SDK reads Android Firebase configuration from `android/build/google-services.json`.

## Firebase setup

1. Create a Firebase project and register the Android app with package name `com.fadeddreams.fangsandclaws` (the package ID currently in this project's local Firebase config).
2. Enable Google under Firebase Authentication sign-in providers and create a Firestore database.
3. Add the Android signing certificate SHA-1 in Firebase. For a release build, register its signing certificate too.
4. In Godot 4.8, use Project → Setup Android Build to install the Gradle template. Enable `gradle_build/use_gradle_build` in the Android export preset and make sure its package/unique name is `com.fadeddreams.fangsandclaws`.
5. Place the downloaded `google-services.json` at `android/build/google-services.json`. This file is ignored by Git. If setting up Android Build recreates the folder, copy the file after the template is installed.
6. The plugin is enabled in `project.godot`. Reload the project so its Firebase autoload is active. Export an Android build and try Google sign-in, then “Save to Cloud” and “Load Cloud Save”.

The optional `cloud_save_config.local.json` file controls the Firestore collection name; copy `cloud_save_config.template.json` and change `saveCollection` only if needed. It defaults to `playerSaves`.

Cloud documents are stored at `{saveCollection}/{Firebase user id}` and hold the game save JSON in `saveJson`. Firebase rules should allow each authenticated user to read and write only their own document. Local saves remain available without sign-in.

Firebase setup references: https://firebase.google.com/docs/auth/android/google-signin and https://docs.godotengine.org/en/4.8/tutorials/export/android_gradle_build.html
