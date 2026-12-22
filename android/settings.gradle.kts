pluginManagement {
    repositories {
        google()
        // Google'in Maven Central aynasi: GitHub makinelerinde Maven Central "429 cok fazla istek" verebiliyor
        maven("https://maven-central.storage-download.googleapis.com/maven2/")
        mavenCentral()
        gradlePluginPortal()
    }
}
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        google()
        // Google'in Maven Central aynasi: GitHub makinelerinde Maven Central "429 cok fazla istek" verebiliyor
        maven("https://maven-central.storage-download.googleapis.com/maven2/")
        mavenCentral()
    }
}
rootProject.name = "FloatingDock"
include(":app")
// yalniz sanal telefon testinde derlenir
if (System.getenv("FD_YARDIMCI") == "1") include(":yardimci")
