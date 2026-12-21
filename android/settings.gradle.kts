pluginManagement {
    repositories { google(); mavenCentral(); gradlePluginPortal() }
}
dependencyResolutionManagement {
    repositories { google(); mavenCentral() }
}
rootProject.name = "Velivo"
include(":app", ":klawiatura", ":komunikator", ":schowek", ":straznik")
