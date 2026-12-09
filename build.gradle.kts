plugins {
    base
}
allprojects {
    group = "msl"
    version = "0.1.0-dev"
    repositories { mavenCentral() }
}
subprojects {
    dependencyLocking { lockAllConfigurations() }
    tasks.withType<JavaCompile>().configureEach { options.encoding = "UTF-8" }
    tasks.withType<Test>().configureEach { useJUnitPlatform() }
}
tasks.named("build") { dependsOn(":core:build", ":app:build") }
tasks.named("clean") { dependsOn(":core:clean", ":app:clean") }
