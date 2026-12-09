#!/usr/bin/env bash
set -euo pipefail
umask 077
source "$(dirname -- "${BASH_SOURCE[0]}")/gradle-network.sh"
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
cd "$work"
printf 'JAVA_HOME=%s\n' "$JAVA_HOME"
javac -version
gradle --version
cat > RuntimeProbe.java <<'JAVA'
public final class RuntimeProbe {
    public static void main(String[] args) {
        System.out.println(System.getProperty("java.runtime.version"));
    }
}
JAVA
javac -Xlint:-options --release 8 RuntimeProbe.java
for v in 8 17 21 25; do
    printf 'Java %s: ' "$v"
    msm_java "$v" -cp . RuntimeProbe
done
printf "rootProject.name = 'environment-smoke-test'\n" > settings.gradle
cat > build.gradle <<'GRADLE'
plugins {
    id 'java'
}
repositories {
    mavenCentral()
}
java {
    toolchain {
        languageVersion = JavaLanguageVersion.of(21)
    }
}
sourceSets {
    integrationTest {
        compileClasspath += sourceSets.main.output
        runtimeClasspath += sourceSets.main.output
    }
}
configurations {
    integrationTestImplementation.extendsFrom testImplementation
    integrationTestRuntimeOnly.extendsFrom testRuntimeOnly
}
dependencies {
    testImplementation 'org.junit.jupiter:junit-jupiter:5.13.4'
    testRuntimeOnly 'org.junit.platform:junit-platform-launcher:1.13.4'
    integrationTestImplementation 'org.testfx:testfx-junit5:4.0.18'
    integrationTestImplementation 'org.hamcrest:hamcrest:2.2'
    ['base', 'graphics', 'controls'].each { module ->
        integrationTestImplementation "org.openjfx:javafx-${module}:21.0.8:linux"
    }
}
tasks.withType(Test).configureEach {
    useJUnitPlatform()
    testLogging {
        events 'passed', 'failed', 'skipped'
        exceptionFormat = 'full'
    }
}
tasks.register('integrationTest', Test) {
    testClassesDirs = sourceSets.integrationTest.output.classesDirs
    classpath = sourceSets.integrationTest.runtimeClasspath
    shouldRunAfter test
}
tasks.named('check') {
    dependsOn integrationTest
}
GRADLE
mkdir -p src/{test,integrationTest}/java
cat > src/test/java/RuntimeTest.java <<'JAVA'
import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.assertEquals;

class RuntimeTest {
    @Test
    void runsOnJava21() {
        assertEquals(21, Runtime.version().feature());
    }
}
JAVA
cat > src/integrationTest/java/JavaFxTest.java <<'JAVA'
import javafx.scene.Scene;
import javafx.scene.control.Button;
import javafx.stage.Stage;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.testfx.api.FxRobot;
import org.testfx.framework.junit5.ApplicationExtension;
import org.testfx.framework.junit5.Start;
import org.testfx.util.WaitForAsyncUtils;
import static org.junit.jupiter.api.Assertions.assertEquals;

@ExtendWith(ApplicationExtension.class)
class JavaFxTest {
    private Button button;

    @Start
    void start(Stage stage) {
        button = new Button("Ready");
        button.setId("probe");
        button.setOnAction(event -> button.setText("Clicked"));
        stage.setScene(new Scene(button, 240, 120));
        stage.show();
    }

    @Test
    void clicksVisibleButton(FxRobot robot) {
        robot.clickOn("#probe");
        WaitForAsyncUtils.waitForFxEvents();
        assertEquals("Clicked", WaitForAsyncUtils.asyncFx(button::getText).get());
    }
}
JAVA
sed -i 's/void clicksVisibleButton(FxRobot robot) {/void clicksVisibleButton(FxRobot robot) throws Exception {/' src/integrationTest/java/JavaFxTest.java
gradle --no-daemon wrapper --gradle-version 8.14.3 --gradle-distribution-url https://downloads.gradle.org/distributions/gradle-8.14.3-bin.zip --gradle-distribution-sha256-sum "$(cat "$MSM_ENV_DIR/gradle.sha256")"
export LD_LIBRARY_PATH="$MSM_ENV_DIR/debian/usr/lib/x86_64-linux-gnu${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
xvfb-run -a -s '-screen 0 1280x800x24' ./gradlew --no-daemon check
