import java.security.KeyStore

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
}

android {
    namespace = "com.winterdeveloper.floatingdock"
    compileSdk = 35

    defaultConfig {
        applicationId = "com.winterdeveloper.floatingdock"
        minSdk = 26
        targetSdk = 35
        // her derlemede artar: yeni APK eskisinin uzerine kurulabilsin
        versionCode = 100 + (System.getenv("GITHUB_RUN_NUMBER")?.toIntOrNull() ?: 0)
        versionName = "2.2.0"
        // deneme APK'si ayri uygulama olarak, kurulu surumun yanina kurulur (imza cakismasi olmaz)
        val deneme = System.getenv("FD_DENEME") == "1"
        if (deneme) { applicationIdSuffix = ".deneme"; versionNameSuffix = "-deneme" }
        manifestPlaceholders["appLabel"] = if (deneme) "FloatingDock Deneme" else "FloatingDock"
    }

    // Imza anahtari repoda DEGIL: GitHub Secrets'tan gelir (FD_KEYSTORE_B64, FD_KEYSTORE_PASSWORD).
    // Yoksa Android'in gecici hata ayiklama anahtari kullanilir (o zaman her yeni APK icin eskisini kaldirmak gerekir).
    val ks = System.getenv("FD_KEYSTORE_FILE")?.let { file(it) }?.takeIf { it.exists() }
    signingConfigs {
        if (ks != null) create("fd") {
            storeFile = ks
            storePassword = System.getenv("FD_KEYSTORE_PASSWORD")
            // anahtarin takma adi dosyadan okunur (Windows'ta olusturulan .pfx rastgele ad verir)
            val store = KeyStore.getInstance("PKCS12")
            ks.inputStream().use { i -> store.load(i, System.getenv("FD_KEYSTORE_PASSWORD").toCharArray()) }
            storeType = "PKCS12"
            keyAlias = store.aliases().toList().first { a -> store.isKeyEntry(a) }
            keyPassword = System.getenv("FD_KEYSTORE_PASSWORD")
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = if (ks != null) signingConfigs.getByName("fd") else signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions {
        jvmTarget = "17"
    }
    buildFeatures {
        compose = true
    }
}

dependencies {
    val composeBom = platform("androidx.compose:compose-bom:2024.12.01")
    implementation(composeBom)
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.foundation:foundation")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.material:material-icons-core")
    implementation("androidx.core:core-ktx:1.15.0")
    implementation("androidx.activity:activity-compose:1.9.3")
    implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.8.7")
    implementation("androidx.savedstate:savedstate-ktx:1.2.1")
    // QR okuma: uygulamanin icinde, internetsiz ve Google Play hizmetleri olmadan calisir
    implementation("com.journeyapps:zxing-android-embedded:4.3.0")
    testImplementation("junit:junit:4.13.2")
}
