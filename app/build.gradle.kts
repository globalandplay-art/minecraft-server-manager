plugins { application }
java { toolchain { languageVersion.set(JavaLanguageVersion.of(21)) } }
val javafxVersion = "21.0.6"
dependencies {
    implementation(project(":core"))
    for (mod in listOf("javafx-base", "javafx-graphics", "javafx-controls")) {
        implementation("org.openjfx:$mod:$javafxVersion:win")
        implementation("org.openjfx:$mod:$javafxVersion:linux")
    }
    testImplementation(platform("org.junit:junit-bom:5.13.4"))
    testImplementation("org.junit.jupiter:junit-jupiter")
    testRuntimeOnly("org.junit.platform:junit-platform-launcher")
}
application { mainClass.set("msl.app.Main") }
val fatJar by tasks.registering(Jar::class) {
    archiveFileName.set("MSL.jar")
    manifest.attributes["Main-Class"] = application.mainClass.get()
    manifest.attributes["Multi-Release"] = "true"
    isPreserveFileTimestamps = false
    isReproducibleFileOrder = true
    duplicatesStrategy = DuplicatesStrategy.EXCLUDE
    from(sourceSets.main.get().output)
    val runtime = configurations.runtimeClasspath
    dependsOn(runtime)
    from(rootProject.file("THIRD-PARTY-NOTICES")) { into("META-INF") }
    runtime.get().incoming.artifactView {
        componentFilter { it is org.gradle.api.artifacts.component.ModuleComponentIdentifier }
    }.files.forEach { dependency ->
        from(zipTree(dependency)) {
            include("META-INF/LICENSE*", "META-INF/NOTICE*", "META-INF/DEPENDENCIES*")
            into("META-INF/msl-notices/" + dependency.nameWithoutExtension)
            includeEmptyDirs = false
        }
    }
    from({ runtime.get().map { if (it.isDirectory) it else zipTree(it) } }) {
        exclude("META-INF/*.SF", "META-INF/*.RSA", "META-INF/*.DSA", "**/module-info.class")
    }
}
tasks.named("assemble") { dependsOn(fatJar) }
