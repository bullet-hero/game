# The RuStore classes are reached only from C# over JNI by string, which R8 cannot see - the same
# situation proguard-user.txt describes for com.vertoker.bullethero. Gated with this module.
-keep class ru.rustore.sdk.review.** { *; }
-keep interface ru.rustore.sdk.review.** { *; }
-keep class ru.rustore.sdk.appupdate.** { *; }
-keep interface ru.rustore.sdk.appupdate.** { *; }
-keep class ru.rustore.sdk.core.** { *; }
-keep interface ru.rustore.sdk.core.** { *; }
-keep class ru.vk.store.sdk.lib.** { *; }
