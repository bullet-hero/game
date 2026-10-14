# The Play classes are reached only from C# over JNI by string, which R8 cannot see - the same
# situation proguard-user.txt describes for com.vertoker.bullethero. Gated with this module.
-keep class com.google.android.play.core.review.** { *; }
-keep class com.google.android.play.core.appupdate.** { *; }
-keep class com.google.android.play.core.install.** { *; }
-keep class com.google.android.gms.tasks.** { *; }
-keep class com.google.android.gms.games.** { *; }
-keep class com.google.android.gms.common.data.** { *; }
