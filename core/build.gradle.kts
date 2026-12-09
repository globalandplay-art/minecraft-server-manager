plugins { `java-library` }
java { toolchain { languageVersion.set(JavaLanguageVersion.of(21)) } }
dependencies {
    api("com.fasterxml.jackson.core:jackson-databind:2.21.4")
    implementation("org.apache.commons:commons-compress:1.28.0")
    testImplementation(platform("org.junit:junit-bom:5.13.4"))
    testImplementation("org.junit.jupiter:junit-jupiter")
    testRuntimeOnly("org.junit.platform:junit-platform-launcher")
}
